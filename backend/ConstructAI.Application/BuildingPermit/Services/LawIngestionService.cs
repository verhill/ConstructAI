using System.Diagnostics;
using ConstructAI.Application.BuildingPermit.DTOs;
using ConstructAI.Domain.Entities;
using ConstructAI.Domain.Enums;
using ConstructAI.Application.BuildingPermit.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Application.BuildingPermit.Services;

/// <summary>
/// Orchestrerar flödet: riksdagen.se → parsning → Voyage-embedding → PostgreSQL.
///
/// Använder befintlig IEmbeddingProvider (Voyage) och IKnowledgeRepository (EF Core).
/// Varje paragraf chunkas vid behov (om > chunkSizeChars) och batchembedas.
/// </summary>
public sealed class LawIngestionService
{
    private readonly ILawSourceProvider         _lawSourceProvider;
    private readonly IEmbeddingProvider         _embeddingProvider;
    private readonly IKnowledgeRepository       _repository;
    private readonly ILogger<LawIngestionService> _logger;
    private readonly int                        _chunkSizeChars;
    private readonly int                        _chunkOverlapChars;

    public LawIngestionService(
        ILawSourceProvider          lawSourceProvider,
        IEmbeddingProvider          embeddingProvider,
        IKnowledgeRepository        repository,
        IConfiguration              configuration,
        ILogger<LawIngestionService> logger)
    {
        _lawSourceProvider = lawSourceProvider;
        _embeddingProvider = embeddingProvider;
        _repository        = repository;
        _logger            = logger;
        _chunkSizeChars    = configuration.GetValue("BuildingPermitChatbot:ChunkSizeChars",    TextChunker.DefaultChunkSizeChars);
        _chunkOverlapChars = configuration.GetValue("BuildingPermitChatbot:ChunkOverlapChars", TextChunker.DefaultChunkOverlapChars);
    }

    /// <summary>
    /// Hämtar och indexerar lagtext för angiven SFS och kapitel.
    /// </summary>
    /// <param name="sfsNumber">SFS-nummer, t.ex. "2010:900".</param>
    /// <param name="chapter">Kapitel att indexera (default 9 för PBL 9 kap.).</param>
    /// <param name="clearExisting">Om true: rensa befintliga PBL-chunks för detta kapitel innan indexering.</param>
    /// <param name="ct">Avbokningstoken.</param>
    public async Task<RefreshResult> RefreshAsync(
        string            sfsNumber      = "2010:900",
        int               chapter        = 9,
        bool              clearExisting  = true,
        CancellationToken ct             = default)
    {
        var sw = Stopwatch.StartNew();

        // ── Steg 1: Rensa gamla chunks ──────────────────────────────────────
        int cleared = 0;
        if (clearExisting)
        {
            cleared = await _repository.DeleteByLawSourceAsync(sfsNumber, chapter, ct);
            _logger.LogInformation(
                "[LawIngestion] Rensade {Count} befintliga chunks för PBL {Chapter} kap.",
                cleared, chapter);
        }

        // ── Steg 2: Hämta lagtext ────────────────────────────────────────────
        LawDocument lawDoc;
        try
        {
            lawDoc = await _lawSourceProvider.FetchAsync(sfsNumber, chapter, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex,
                "[LawIngestion] Kunde inte hämta SFS {SfsNumber} kapitel {Chapter}.",
                sfsNumber, chapter);
            throw;
        }

        _logger.LogInformation(
            "[LawIngestion] Hämtade {Count} paragrafer ur {Title} ({Amendment}).",
            lawDoc.Paragraphs.Count, lawDoc.Title, lawDoc.LatestAmendment);

        if (lawDoc.Paragraphs.Count == 0)
        {
            sw.Stop();
            return new RefreshResult(
                SfsNumber:             sfsNumber,
                LawVersion:           lawDoc.LatestAmendment,
                ValidFrom:            lawDoc.ValidFrom,
                SourceUrl:            lawDoc.SourceUrl,
                Chapter:              chapter,
                TotalParagraphsFound: 0,
                TotalSeeded:          0,
                TotalFailed:          0,
                TotalTokens:          0,
                ElapsedMs:            sw.ElapsedMilliseconds,
                ClearedBeforeRefresh: cleared);
        }

        // ── Steg 3: Bygg chunk-arbetsenheter ────────────────────────────────
        // Varje paragraf kan producera 1–N chunks om den är lång
        var workItems = BuildWorkItems(lawDoc, chapter);

        _logger.LogInformation(
            "[LawIngestion] {Paragraphs} paragrafer → {Chunks} chunks att embedda.",
            lawDoc.Paragraphs.Count, workItems.Count);

        // ── Steg 4: Batch-embedda alla chunks ───────────────────────────────
        IReadOnlyList<float[]> embeddings;
        try
        {
            var texts = workItems.Select(w => w.Text).ToList();
            embeddings = await _embeddingProvider.EmbedBatchAsync(texts, EmbeddingInputType.Document, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "[LawIngestion] Embedding misslyckades för SFS {SfsNumber}.", sfsNumber);
            throw;
        }

        // ── Steg 5: Skapa och spara entiteter ───────────────────────────────
        int seeded = 0;
        int failed = 0;

        var now      = DateTimeOffset.UtcNow;
        var entities = new List<KnowledgeChunk>(workItems.Count);

        for (int i = 0; i < workItems.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var item = workItems[i];
                entities.Add(new KnowledgeChunk
                {
                    SourceType      = KnowledgeSourceType.PBL,
                    SourceReference = item.SourceReference,
                    Municipality    = null,
                    Content         = item.Text,
                    Embedding       = embeddings[i],
                    EmbeddingModel  = _embeddingProvider.ModelName,
                    CreatedAt       = now,
                    IndexedAt       = now,
                    // Per-paragraf-version har prioritet — faller tillbaka på dokument-nivå
                    LawVersion      = item.LastAmendment ?? lawDoc.LatestAmendment,
                    LawValidFrom    = lawDoc.ValidFrom,
                    SourceUrl       = lawDoc.SourceUrl
                });
                seeded++;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                failed++;
                _logger.LogError(ex,
                    "[LawIngestion] Misslyckades att skapa chunk {Index} ({Reference}).",
                    i, workItems[i].SourceReference);
            }
        }

        await _repository.AddChunksAsync(entities, ct);
        await _repository.SaveChangesAsync(ct);

        sw.Stop();

        _logger.LogInformation(
            "[LawIngestion] Klar. Indexerade: {Seeded}, Misslyckade: {Failed}, " +
            "Raderade: {Cleared}, Tid: {Ms}ms.",
            seeded, failed, cleared, sw.ElapsedMilliseconds);

        return new RefreshResult(
            SfsNumber:             sfsNumber,
            LawVersion:           lawDoc.LatestAmendment,
            ValidFrom:            lawDoc.ValidFrom,
            SourceUrl:            lawDoc.SourceUrl,
            Chapter:              chapter,
            TotalParagraphsFound: lawDoc.Paragraphs.Count,
            TotalSeeded:          seeded,
            TotalFailed:          failed,
            TotalTokens:          0,   // Tokenförbrukning loggas per batch av Voyage-providern
            ElapsedMs:            sw.ElapsedMilliseconds,
            ClearedBeforeRefresh: cleared);
    }

    // ─── Privata hjälpmetoder ─────────────────────────────────────────────────

    /// <summary>
    /// Chunkar varje paragraf och returnerar platt lista med arbetsenheter.
    /// </summary>
    private List<ChunkWorkItem> BuildWorkItems(LawDocument doc, int chapter)
    {
        var items = new List<ChunkWorkItem>();

        foreach (var para in doc.Paragraphs)
        {
            if (string.IsNullOrWhiteSpace(para.Content)) continue;

            var rawChunks = TextChunker.Chunk(para.Content, _chunkSizeChars, _chunkOverlapChars);
            foreach (var chunk in rawChunks)
            {
                if (!string.IsNullOrWhiteSpace(chunk))
                    items.Add(new ChunkWorkItem(chunk, para.SourceReference, para.LastAmendment));
            }
        }

        return items;
    }

    private readonly record struct ChunkWorkItem(
        string  Text,
        string  SourceReference,
        string? LastAmendment);
}
