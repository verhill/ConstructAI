namespace ConstructAI.Application.Design.Models;

public sealed class ConceptImageGenerationResult
{
    public string ImageDataUrl { get; set; } = "";
    public string OriginalPrompt { get; set; } = "";
    public string PromptUsedForImage { get; set; } = "";
    public string? RefinedPrompt { get; set; }
    public ConceptImageGenerationDebugInfo? Debug { get; set; }
}

public sealed class ConceptImageGenerationDebugInfo
{
    public bool PromptRefinerEnabled { get; set; }
    public bool PromptRefinerApplied { get; set; }
    public string? PromptRefinerModel { get; set; }
    public string? PromptRefinerError { get; set; }

    public bool FootprintVisionEnabled { get; set; }
    public bool FootprintVisionApplied { get; set; }
    public string? FootprintVisionModel { get; set; }
    public string? FootprintVisionError { get; set; }

    public string? FootprintAnalysisJson { get; set; }
}
