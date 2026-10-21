namespace ConstructAI.Application.Design.Prompts;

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

    // Words that can cause the model to generate humans or animals — stripped from userPrompt.
    private static readonly string[] _humanAnimalWords =
    [
        "people", "family", "person", "cat", "dog", "children", "kids", "man", "woman", "couple",
    ];

    private static string SanitizeUserPrompt(string input)
    {
        var result = input;
        foreach (var word in _humanAnimalWords)
            result = System.Text.RegularExpressions.Regex.Replace(
                result, @"\b" + word + @"\b", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // Collapse runs of whitespace left by removed words
        result = System.Text.RegularExpressions.Regex.Replace(result.Trim(), @"\s{2,}", " ");
        return result;
    }

    public string BuildConceptPrompt(
        string userPrompt,
        string preset,
        string? houseShapeKey = null,
        bool hasShapeReference = false,
        string? shapeImageUrl = null)
    {
        var sanitizedUserPrompt = SanitizeUserPrompt(userPrompt);

        var presetText = preset.ToLowerInvariant() switch
        {
            "modern" => "Modern villa, clean lines, large windows, contemporary materials.",
            "scandi" => "Scandinavian modern, light facade, natural wood tone throughout, minimal detailing.",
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
            "ushape"    => "BUILDING SHAPE — NON-NEGOTIABLE: U-SHAPED house. " +
                           "The building has THREE wings: one long back wing and two parallel side wings " +
                           "extending forward from each end of the back wing, forming a U. " +
                           "There is an open courtyard or garden space enclosed between the three wings. " +
                           "The courtyard opening faces toward the camera. " +
                           "This is NOT an L-shape. This is NOT a rectangle. This is a U. " +
                           "Three wings. Open center courtyard. U-shape. " +
                           "The camera is positioned looking into the open courtyard from the front " +
                           "so all three wings are visible simultaneously — left wing, back wing, right wing. " +
                           "If the generated building does not have three wings with an open courtyard, " +
                           "the prompt has been misunderstood — it must be a U-shape.",
            _           => null
        };

        // negative constraint → subject → shape (CRITICAL) → silhouette → camera/photo → shape reminder → design brief → style → surroundings
        var lines = new System.Collections.Generic.List<string>();

        // Problem 1: hard negative constraint on the very first line
        lines.Add("NO PEOPLE. NO ANIMALS. NO CATS. NO DOGS. NO HUMANS. NO FIGURES. ONLY THE HOUSE AND ITS SURROUNDINGS. This is exclusively an architectural photograph of a building.");

        lines.Add("A single-family residential house. Exterior view. This is an architectural photograph of a house. The subject is a house. Not a person, not an animal, not an object — a house.");

        if (!string.IsNullOrWhiteSpace(shapeCue))
            lines.Add("BUILDING SHAPE — NON-NEGOTIABLE: " + shapeCue + " The camera angle must be chosen to make this shape clearly readable. The 3/4 view must show both the primary wing and the offset wing simultaneously so the " + normalizedShapeKey + " shape is immediately obvious to any viewer.");

        if (!string.IsNullOrWhiteSpace(shapeImageUrl))
        {
            var silhouetteLine = "Match this exact silhouette massing: " + shapeImageUrl;
            if (normalizedShapeKey == "ushape")
                silhouetteLine += " The silhouette reference image shows a U-shaped footprint. Match it exactly. Three wings. Open courtyard facing viewer.";
            lines.Add(silhouetteLine);
        }

        lines.Add("Photorealistic architectural photograph shot on location with a full-frame camera, 24-35mm lens, f/8, ISO 200, natural daylight. Real photograph, not CGI, not a render.");
        lines.Add("Camera angle: 3/4 front-corner view, eye-level (1.6 m), slight upward tilt.");
        lines.Add("");

        // Problem 3: shape reminder immediately before the design brief
        if (!string.IsNullOrWhiteSpace(normalizedShapeKey))
            lines.Add("REMINDER: The building shape is " + normalizedShapeKey + ". The image must show this shape clearly.");

        // Problem 2: sanitized userPrompt
        lines.Add("Design brief: " + sanitizedUserPrompt.Trim());
        lines.Add("Architectural style: " + presetText);
        lines.Add("The entire facade must use ONE single material only — no mixed cladding, no material combinations, no accent panels, no contrasting sections. The same material covers every wall surface from foundation to roofline.");
        lines.Add("Roof, windows and materials must be clearly visible and match the design brief.");
        lines.Add("Lighting: golden hour or soft overcast Nordic afternoon light. Real atmospheric sky with natural clouds — no gradient sky, no studio lighting. Sunlight casting natural soft shadows on the facade.");
        lines.Add("Surroundings: natural Nordic surroundings — uneven grass lawn, gravel driveway, birch trees strictly at the sides and behind the building, never in front of the facade. No decorative boulders or rocks. No CGI ground plane.");
        lines.Add("Exclude: people, cars, bicycles, street furniture, text, watermarks, logos, interior views.");
        lines.Add("Photography style: Hasselblad medium format, architectural editorial photography. The image must be indistinguishable from a real on-site photograph.");

        var builtPrompt = string.Join('\n', lines);
        System.Console.WriteLine("[PromptBuilder] Built prompt:\n" + builtPrompt + "\n");
        return builtPrompt;
    }
}
