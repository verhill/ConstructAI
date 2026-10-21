using ConstructAI.Application.BuildingPermit.DTOs;

namespace ConstructAI.Application.BuildingPermit.Interfaces;

/// <summary>
/// Orchestrerar RAG-flödet för bygglovsfrågor och indexering av kunskapsbasen.
/// </summary>
public interface IBuildingPermitService
{
    /// <summary>
    /// Besvarar en bygglovsfråga via semantisk sökning + Claude.
    /// </summary>
    Task<BuildingPermitAnswerDto> AskAsync(AskBuildingPermitRequest request, CancellationToken ct = default);

    /// <summary>
    /// Indexerar ett textdokument till kunskapsbasen.
    /// Texten chunkas automatiskt med overlap innan embedding genereras.
    /// </summary>
    Task IngestAsync(IngestKnowledgeRequest request, CancellationToken ct = default);
}
