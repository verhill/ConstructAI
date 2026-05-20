using ConstructAI.Application.Models.Image;

namespace ConstructAI.Application.Interfaces;

public interface IImageGenerationService
{
    Task<ConceptImageGenerationResult> GenerateConceptImageAsync(
        string finalPrompt,
        string size,
        CancellationToken ct,
        string? shapeImageUrl = null
    );
}
