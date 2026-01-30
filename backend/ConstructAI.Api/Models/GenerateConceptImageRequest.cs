namespace ConstructAI.Api.Models;

public record GenerateConceptImageRequest(
    string UserPrompt,
    string? Preset,
    string? Size
);
