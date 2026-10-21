using ConstructAI.Application.House3D.Models;

namespace ConstructAI.Application.House3D.Interfaces;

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
