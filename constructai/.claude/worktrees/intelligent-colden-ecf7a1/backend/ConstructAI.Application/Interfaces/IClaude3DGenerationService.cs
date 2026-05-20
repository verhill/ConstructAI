using ConstructAI.Application.Models.House3D;

namespace ConstructAI.Application.Interfaces;

public interface IClaude3DGenerationService
{
    Task<House3DModel> GenerateModelAsync(
        IReadOnlyList<CloudinaryImage> images,
        GeneratedPrompt prompt,
        string exteriorUrl,
        string plattaUrl,
        string floorPlanUrl,
        CancellationToken ct = default);
}
