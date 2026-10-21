using ConstructAI.Application.House3D.Models;

namespace ConstructAI.Application.House3D.Interfaces;

public interface IClaude3DPromptService
{
    Task<GeneratedPrompt> AnalyzeImagesAsync(
        CloudinaryImage exteriorImage,
        CloudinaryImage plattaImage,
        CloudinaryImage floorPlanImage,
        string imagenPrompt = "",
        CancellationToken ct = default);
}
