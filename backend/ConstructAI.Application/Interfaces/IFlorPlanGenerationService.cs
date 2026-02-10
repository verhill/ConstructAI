using ConstructAI.Application.Models.FloorPlan;

namespace ConstructAI.Application.Interfaces;

public interface IFloorPlanGenerationService
{
    Task<FloorPlanSpecDto> GenerateFromImageAsync(
        string imageUrl,
        long conceptPublicId,
        int seed,
        string? userPrompt,
        int? floors,
        double? targetAreaM2,
        CancellationToken ct);
}
