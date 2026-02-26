namespace ConstructAI.Application.Prompt;

public class PromptBuilder
{
    // Cloudinary URLs for house footprint reference images.
    private static readonly IReadOnlyDictionary<string, string> ShapeImageUrls =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["rectangle"] = "https://res.cloudinary.com/dym2jcctn/image/upload/v1771185999/RectangelShape_isjj9p.png",
            ["square"]    = "https://res.cloudinary.com/dym2jcctn/image/upload/v1771186001/SquareShape_oopees.png",
            ["lshape"]    = "https://res.cloudinary.com/dym2jcctn/image/upload/v1771185983/Lshape_mes2e1.png",
            ["ushape"]    = "https://res.cloudinary.com/dym2jcctn/image/upload/v1771843346/UpdateU_qk1r69.png",
        };

    /// <summary>Returns the Cloudinary image URL for the given shape key, or null if unknown.</summary>
    public string? GetShapeImageUrl(string? shapeKey) =>
        shapeKey is not null && ShapeImageUrls.TryGetValue(shapeKey, out var url) ? url : null;

    public string? NormalizeHouseShapeKey(string? shapeKey)
    {
        if (string.IsNullOrWhiteSpace(shapeKey))
            return null;

        var key = shapeKey.Trim().ToLowerInvariant();
        return ShapeImageUrls.ContainsKey(key) ? key : null;
    }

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

    public string BuildConceptPrompt(
        string userPrompt,
        string preset,
        string? houseShapeKey = null,
        bool hasShapeReference = false,
        string? shapeImageUrl = null)
    {
        var presetText = preset.ToLowerInvariant() switch
        {
            "modern" => "Modern villa, clean lines, large windows, contemporary materials.",
            "scandi" => "Scandinavian modern, light facade, natural wood accents, minimal detailing.",
            "minimal" => "Minimalist architecture, simple volumes, restrained palette, sharp geometry.",
            "classic" => "Classic villa proportions, balanced facade, subtle traditional details, warm materials.",
            _ => "Scandinavian modern, clean lines, light facade, natural wood accents."
        };

        var normalizedShapeKey = NormalizeHouseShapeKey(houseShapeKey);
        var shapeCue = normalizedShapeKey switch
        {
            "rectangle" => "Use a simple rectangular house footprint — one straight continuous block.",
            "square"    => "Use a compact square house footprint — balanced and equal on all sides.",
            "lshape"    => "Use an L-shaped house footprint with a clear offset wing creating an L.",
            "ushape"    => "Use a U-shaped house footprint framing an open courtyard between two symmetrical parallel wings.",
            _           => null
        };

        // Mirror the prompt structure that produces correct results:
        // camera/setup → design brief → architectural cues → footprint cue → reference URL
        var lines = new List<string>
        {
            "Create a high-quality exterior concept render of a single-family house.",
            "3/4 front view, eye-level camera, daytime soft lighting, neutral surroundings.",
            "No people, no cars, no text, no watermark.",
            "Focus on clear building massing, roof shape, and openings.",
            "",
            $"Design brief: {userPrompt.Trim()}",
            $"Architectural cues: {presetText}",
        };

        if (!string.IsNullOrWhiteSpace(shapeCue))
            lines.Add($"Footprint cue: {shapeCue}");

        if (!string.IsNullOrWhiteSpace(shapeImageUrl))
            lines.Add($"Reference silhouette image URL: {shapeImageUrl}");

        return string.Join('\n', lines);
    }
}
