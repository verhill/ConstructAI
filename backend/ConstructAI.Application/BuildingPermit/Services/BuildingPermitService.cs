using ConstructAI.Application.BuildingPermit.DTOs;
using ConstructAI.Domain.Entities;
using ConstructAI.Application.BuildingPermit.Interfaces;
using Microsoft.Extensions.Configuration;

namespace ConstructAI.Application.BuildingPermit.Services;

/// <summary>
/// Orchestrerar RAG-flödet:
/// fråga → embedding → cosine similarity → top-K context → Claude → svar.
/// </summary>
public sealed class BuildingPermitService : IBuildingPermitService
{
    private const string Disclaimer =
        "Detta svar är informationsstöd och utgör inte juridisk rådgivning. " +
        "Kontakta kommunens bygglovshandläggare för bindande besked.";

    private readonly IBuildingPermitChatProvider _chatProvider;
    private readonly IEmbeddingProvider          _embeddingProvider;
    private readonly IKnowledgeRepository        _repository;
    private readonly int                         _topK;
    private readonly int                         _chunkSizeChars;
    private readonly int                         _chunkOverlapChars;

    public BuildingPermitService(
        IBuildingPermitChatProvider chatProvider,
        IEmbeddingProvider          embeddingProvider,
        IKnowledgeRepository        repository,
        IConfiguration              configuration)
    {
        _chatProvider      = chatProvider;
        _embeddingProvider = embeddingProvider;
        _repository        = repository;
        _topK              = int.TryParse(configuration["BuildingPermitChatbot:TopKChunks"], out var k) ? k : 8;
        _chunkSizeChars    = int.TryParse(configuration["BuildingPermitChatbot:ChunkSizeChars"], out var cs) ? cs : TextChunker.DefaultChunkSizeChars;
        _chunkOverlapChars = int.TryParse(configuration["BuildingPermitChatbot:ChunkOverlapChars"], out var co) ? co : TextChunker.DefaultChunkOverlapChars;
    }

    /// <inheritdoc/>
    public async Task<BuildingPermitAnswerDto> AskAsync(
        AskBuildingPermitRequest request,
        CancellationToken ct = default)
    {
        // Steg 1: Generera embedding för frågan — Query-typ ger bättre träffar i Voyage
        var questionEmbedding = await _embeddingProvider.EmbedAsync(request.Question, EmbeddingInputType.Query, ct);

        // Steg 2: Hämta kandidatdokument (nationell lagtext + kommunspecifika)
        var candidates = await _repository.GetRelevantChunksAsync(request.Municipality, ct);

        if (candidates.Count == 0)
        {
            return new BuildingPermitAnswerDto(
                "Jag kan inte svara säkert på detta. Kontakta kommunens bygglovshandläggare för bindande besked.",
                Array.Empty<KnowledgeSourceDto>(),
                Disclaimer);
        }

        // Steg 3: Beräkna cosine similarity och välj top-K
        var topChunks = candidates
            .Where(c => c.Embedding.Length == questionEmbedding.Length)
            .Select(c => (Chunk: c, Score: VectorSimilarityCalculator.CosineSimilarity(questionEmbedding, c.Embedding)))
            .OrderByDescending(x => x.Score)
            .Take(_topK)
            .Select(x => x.Chunk)
            .ToList();

        // Steg 4: Bygg kontextsträng med tydliga källreferenser
        var context = BuildContext(topChunks);

        // Steg 5: Anropa Claude
        var answer = await _chatProvider.AskAsync(request.Question, context, ct);

        // Steg 6: Bygg källlistan (deduplikera per referens)
        var sources = topChunks
            .DistinctBy(c => c.SourceReference)
            .Select(c => new KnowledgeSourceDto(
                c.SourceType.ToString(),
                c.SourceReference,
                c.Municipality))
            .ToList();

        return new BuildingPermitAnswerDto(answer, sources, Disclaimer);
    }

    /// <inheritdoc/>
    public async Task IngestAsync(IngestKnowledgeRequest request, CancellationToken ct = default)
    {
        var chunks = TextChunker.Chunk(request.Content, _chunkSizeChars, _chunkOverlapChars);

        var entities = new List<KnowledgeChunk>(chunks.Count);
        foreach (var chunk in chunks)
        {
            // Document-typ vid indexering — komplementärt till Query vid sökning
            var embedding = await _embeddingProvider.EmbedAsync(chunk, EmbeddingInputType.Document, ct);
            entities.Add(new KnowledgeChunk
            {
                SourceType       = request.SourceType,
                SourceReference  = request.SourceReference,
                Municipality     = request.Municipality,
                Content          = chunk,
                Embedding        = embedding,
                EmbeddingModel   = _embeddingProvider.ModelName,
                CreatedAt        = DateTimeOffset.UtcNow
            });
        }

        await _repository.AddChunksAsync(entities, ct);
        await _repository.SaveChangesAsync(ct);
    }

    private static string BuildContext(IReadOnlyList<KnowledgeChunk> chunks)
    {
        var parts = chunks.Select((c, i) =>
            $"[Källa {i + 1}: {c.SourceReference}]\n{c.Content}");
        return string.Join("\n\n---\n\n", parts);
    }
}
