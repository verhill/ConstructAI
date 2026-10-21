namespace ConstructAI.Api.Design.Models;

public sealed record GenerateConceptImageResponse(
    string ConceptId,
    long ConceptPublicId,
    string ImageUrl,
    string? ImagePublicId,
    string Prompt,
    string ImagePromptUsed,
    string? RefinedPrompt,
    GenerateConceptImageDebugResponse? ImageDebug
);

public sealed record GenerateConceptImageDebugResponse(
    bool PromptRefinerEnabled,
    bool PromptRefinerApplied,
    string? PromptRefinerModel,
    string? PromptRefinerError,
    bool FootprintVisionEnabled,
    bool FootprintVisionApplied,
    string? FootprintVisionModel,
    string? FootprintVisionError,
    string? FootprintAnalysisJson
);
