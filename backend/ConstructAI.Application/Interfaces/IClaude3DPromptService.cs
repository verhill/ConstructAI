using ConstructAI.Application.Models.House3D;

namespace ConstructAI.Application.Interfaces;

public interface IClaude3DPromptService
{
    Task<GeneratedPrompt> AnalyzeImagesAsync(
        IReadOnlyList<CloudinaryImage> images,
        string exteriorUrl,
        string plattaUrl,
        string floorPlanUrl,
        CancellationToken ct = default);
}
