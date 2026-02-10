namespace ConstructAI.Api.Models;

public sealed record GenerateConceptImageResponse(
    string ConceptId,
    string ImageDataUrl,
    string FinalPrompt
);
