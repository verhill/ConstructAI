using ConstructAI.Application.Models.House3D;

namespace ConstructAI.Application.Interfaces;

public interface IClaude3DPromptService
{
    Task<GeneratedPrompt> AnalyzeImagesAsync(
        CloudinaryImage exteriorImage,
        CloudinaryImage plattaImage,
        CloudinaryImage floorPlanImage,
        string imagenPrompt = "",
        CancellationToken ct = default);
}
