using ConstructAI.Domain.Entities;
using ConstructAI.Domain.Enums;
using ConstructAI.Application.BuildingPermit.Interfaces;
using ConstructAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Infrastructure.BuildingPermit;

/// <summary>
/// EF Core-implementation av IKnowledgeRepository.
/// Hämtar nationell lagtext alltid, plus kommunspecifika chunks om municipality är angiven.
/// </summary>
public sealed class KnowledgeRepository : IKnowledgeRepository
{
    private readonly ConstructAIDbContext           _context;
    private readonly ILogger<KnowledgeRepository>  _logger;

    public KnowledgeRepository(
        ConstructAIDbContext          context,
        ILogger<KnowledgeRepository> logger)
    {
        _context = context;
        _logger  = logger;
    }

    /// <inheritdoc/>
    public async Task AddChunksAsync(IEnumerable<KnowledgeChunk> chunks, CancellationToken ct = default)
    {
        await _context.KnowledgeChunks.AddRangeAsync(chunks, ct);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<KnowledgeChunk>> GetRelevantChunksAsync(
        string? municipality,
        CancellationToken ct = default)
    {
        IQueryable<KnowledgeChunk> query = _context.KnowledgeChunks;

        if (!string.IsNullOrWhiteSpace(municipality))
        {
            // Returnera nationell lagtext (Municipality == null) ELLER kommunspecifikt
            query = query.Where(x => x.Municipality == null || x.Municipality == municipality);
        }
        else
        {
            // Ingen kommun angiven — returnera enbart nationell lagtext
            query = query.Where(x => x.Municipality == null);
        }

        return await query.ToListAsync(ct);
    }

    /// <inheritdoc/>
    public async Task<int> CountAsync(CancellationToken ct = default)
    {
        return await _context.KnowledgeChunks.CountAsync(ct);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteByLawSourceAsync(
        string sfsNumber,
        int? chapter,
        CancellationToken ct = default)
    {
        // Matcha SourceType == PBL och SourceReference-prefix "PBL {chapter} kap."
        var sourceTypeStr = KnowledgeSourceType.PBL.ToString();

        IQueryable<KnowledgeChunk> query = _context.KnowledgeChunks
            .Where(x => x.SourceType == KnowledgeSourceType.PBL);

        if (chapter.HasValue)
        {
            var prefix = $"PBL {chapter.Value} kap.";
            query = query.Where(x => x.SourceReference.StartsWith(prefix));
        }

        var toDelete = await query.ToListAsync(ct);

        if (toDelete.Count == 0)
        {
            _logger.LogInformation(
                "[KnowledgeRepository] Inga chunks att ta bort för SFS {SfsNumber}, kapitel {Chapter}.",
                sfsNumber, chapter);
            return 0;
        }

        _context.KnowledgeChunks.RemoveRange(toDelete);
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation(
            "[KnowledgeRepository] Tog bort {Count} PBL-chunks för SFS {SfsNumber}, kapitel {Chapter}.",
            toDelete.Count, sfsNumber, chapter);

        return toDelete.Count;
    }

    /// <inheritdoc/>
    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        return await _context.SaveChangesAsync(ct);
    }
}
