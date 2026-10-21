using System.Diagnostics;
using ConstructAI.Application.BuildingPermit.DTOs;
using ConstructAI.Application.BuildingPermit.Interfaces;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Api.BuildingPermit.Seed;

/// <summary>
/// Seeder för kunskapsbasen — indexerar PBL 9 kap., BBR-avsnitt och allmänna
/// bygglovsöversikter via den befintliga IBuildingPermitService-pipelinen.
///
/// Registreras som Scoped i DI eftersom IBuildingPermitService är Scoped.
/// Används av KnowledgeAdminController (/api/admin/knowledge/seed) samt
/// av startup-hooken om BuildingPermitChatbot:SeedOnStartup är true.
/// </summary>
public sealed class BuildingPermitSeeder
{
    private static readonly IReadOnlyList<KnowledgeSeedItem> AllItems =
    [
        .. Pbl9Kap.Items,
        .. BbrAvsnitt.Items,
        .. PblAllmant.Items
    ];

    private readonly IBuildingPermitService          _service;
    private readonly IKnowledgeRepository            _repository;
    private readonly ILogger<BuildingPermitSeeder>   _logger;

    public BuildingPermitSeeder(
        IBuildingPermitService        service,
        IKnowledgeRepository          repository,
        ILogger<BuildingPermitSeeder> logger)
    {
        _service    = service;
        _repository = repository;
        _logger     = logger;
    }

    /// <summary>
    /// Indexerar alla seed-items till kunskapsbasen.
    /// </summary>
    /// <param name="force">
    /// Om true: seeda även om databasen redan innehåller chunks.
    /// Om false (default): hoppa över om chunks redan finns.
    /// </param>
    /// <param name="ct">Avbokningstoken.</param>
    /// <returns>Resultat med antal indexerade items, tid och skippstatus.</returns>
    public async Task<SeedResult> SeedAsync(bool force = false, CancellationToken ct = default)
    {
        var existing = await _repository.CountAsync(ct);

        if (existing > 0 && !force)
        {
            _logger.LogWarning(
                "[Seeder] Kunskapsbasen innehåller redan {Count} chunks. " +
                "Seedning hoppas över. Använd force=true för att skriva över.",
                existing);

            return new SeedResult(TotalSeeded: 0, TotalTokens: 0, ElapsedMs: 0, Skipped: true);
        }

        if (existing > 0 && force)
        {
            _logger.LogWarning(
                "[Seeder] force=true: seeder körs trots att {Count} chunks redan finns. " +
                "Befintliga chunks behålls — för att rensa, kör UpgradeToVoyageEmbeddings-migration.",
                existing);
        }

        _logger.LogInformation("[Seeder] Startar indexering av {Total} seed-items.", AllItems.Count);

        var sw      = Stopwatch.StartNew();
        int seeded  = 0;
        int failed  = 0;

        foreach (var item in AllItems)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                await _service.IngestAsync(
                    new IngestKnowledgeRequest(
                        item.SourceType,
                        item.SourceReference,
                        item.Municipality,
                        item.Content),
                    ct);

                seeded++;

                if (seeded % 5 == 0 || seeded == AllItems.Count)
                {
                    _logger.LogInformation(
                        "[Seeder] Framsteg: {Done}/{Total} items indexerade ({ElapsedMs} ms).",
                        seeded, AllItems.Count, sw.ElapsedMilliseconds);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                failed++;
                _logger.LogError(ex,
                    "[Seeder] Misslyckades att indexera '{Reference}'. Fortsätter med resterande.",
                    item.SourceReference);
            }
        }

        sw.Stop();

        _logger.LogInformation(
            "[Seeder] Klar. Indexerade: {Seeded}, Misslyckade: {Failed}, Total tid: {Ms} ms.",
            seeded, failed, sw.ElapsedMilliseconds);

        return new SeedResult(
            TotalSeeded: seeded,
            TotalTokens: 0,    // Tokens loggas per batch i Serilog under [Voyage]-prefix
            ElapsedMs:   sw.ElapsedMilliseconds,
            Skipped:     false);
    }

    /// <summary>Returnerar totalt antal seed-items tillgängliga i alla kategorier.</summary>
    public static int TotalAvailableItems => AllItems.Count;
}
