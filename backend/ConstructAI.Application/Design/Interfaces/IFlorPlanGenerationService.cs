using ConstructAI.Application.Design.Models;

namespace ConstructAI.Application.Design.Interfaces;

public interface IFloorPlanGenerationService
{
    Task<FloorPlanSvgResult> GenerateFromShapeAsync(
        string? shapeKey,
        string? shapeImageUrl,
        string? conceptImageUrl,
        long conceptPublicId,
        int seed,
        string? userPrompt,
        int? floors,
        double? targetAreaM2,
        CancellationToken ct);
}
