namespace ConstructAI.Application.Interfaces;

public interface IImageGenerationService
{
    Task<string> GenerateConceptImageAsync(
        string finalPrompt,
        string size,
        CancellationToken ct
    );
}
