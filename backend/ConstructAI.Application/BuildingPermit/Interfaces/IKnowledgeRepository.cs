using ConstructAI.Domain.Entities;

namespace ConstructAI.Application.BuildingPermit.Interfaces;

/// <summary>
/// Repository för kunskapsbasen av KnowledgeChunks.
/// </summary>
public interface IKnowledgeRepository
{
    /// <summary>Lägger till en samling chunks i databasen.</summary>
    Task AddChunksAsync(IEnumerable<KnowledgeChunk> chunks, CancellationToken ct = default);

    /// <summary>
    /// Hämtar alla relevanta chunks för angiven kommun.
    /// Returnerar alltid nationell lagtext (Municipality == null) samt,
    /// om municipality är angiven, kommunspecifika chunks.
    /// </summary>
    Task<IReadOnlyList<KnowledgeChunk>> GetRelevantChunksAsync(string? municipality, CancellationToken ct = default);

    /// <summary>Räknar totalt antal chunks i kunskapsbasen.</summary>
    Task<int> CountAsync(CancellationToken ct = default);

    /// <summary>
    /// Tar bort alla PBL-chunks för angivet kapitel.
    /// Matchar SourceReference-mönstret "PBL {chapter} kap." och SourceType == PBL.
    /// Om chapter är null tas alla PBL-chunks bort oavsett kapitel.
    /// </summary>
    /// <param name="sfsNumber">SFS-nummer för loggning, t.ex. "2010:900".</param>
    /// <param name="chapter">Kapitelnummer att begränsa borttagningen till.</param>
    /// <param name="ct">Avbokningstoken.</param>
    /// <returns>Antal borttagna chunks.</returns>
    Task<int> DeleteByLawSourceAsync(
        string sfsNumber,
        int? chapter,
        CancellationToken ct = default);

    /// <summary>Persisterar väntande ändringar till databasen.</summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
