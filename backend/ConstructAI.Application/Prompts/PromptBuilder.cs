namespace ConstructAI.Application.Prompt;

public class PromptBuilder
{
    public string NormalizeSize(string? size)
    {
        return size?.Trim() switch
        {
            "1024x1024" => "1024x1024",
            "1536x1024" => "1536x1024",
            "1024x1536" => "1024x1536",
            "auto" => "auto",
            null or "" => "1024x1024",
            _ => "1024x1024"
        };
    }

    public string BuildConceptPrompt(string userPrompt, string preset)
    {
        var presetText = preset.ToLowerInvariant() switch
        {
            "modern" => "Modern villa, clean lines, large windows, contemporary materials.",
            "scandi" => "Scandinavian modern, light facade, natural wood accents, minimal detailing.",
            "minimal" => "Minimalist architecture, simple volumes, restrained palette, sharp geometry.",
            "classic" => "Classic villa proportions, balanced facade, subtle traditional details, warm materials.",
            _ => "Scandinavian modern, clean lines, light facade, natural wood accents."
        };

        return string.Join('\n', new[]
        {
            "Create a high-quality exterior concept render of a single-family house.",
            "3/4 front view, eye-level camera, daytime soft lighting, neutral surroundings.",
            "No people, no cars, no text, no watermark.",
            "Focus on clear building massing, roof shape, and openings.",
            "",
            $"Design brief: {userPrompt.Trim()}",
            $"Architectural cues: {presetText}"
        });
    }
}
