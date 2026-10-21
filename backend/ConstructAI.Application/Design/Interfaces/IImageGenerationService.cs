using ConstructAI.Application.Design.Models;

namespace ConstructAI.Application.Design.Interfaces;

public interface IImageGenerationService
{
    Task<ConceptImageGenerationResult> GenerateConceptImageAsync(
        string finalPrompt,
        string size,
        CancellationToken ct,
        string? shapeImageUrl = null
    );
}
