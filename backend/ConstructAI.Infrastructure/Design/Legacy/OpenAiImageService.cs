using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.Design.Interfaces;
using ConstructAI.Application.Design.Models;
using Microsoft.Extensions.Configuration;

namespace ConstructAI.Infrastructure.Design.Legacy;

public class OpenAiImageService : IImageGenerationService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        WriteIndented = true
    };

    public OpenAiImageService(IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _httpClientFactory = httpClientFactory;
        _config = config;
    }

    public async Task<ConceptImageGenerationResult> GenerateConceptImageAsync(
        string finalPrompt,
        string size,
        CancellationToken ct,
        string? shapeImageUrl = null)
    {
        var apiKey =
            _config["OpenAI:ApiKey"] ??
            _config["OPENAI_API_KEY"] ??
            Environment.GetEnvironmentVariable("OPENAI_API_KEY");

        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("OpenAI API key saknas (OpenAI:ApiKey eller OPENAI_API_KEY).");

        var client = _httpClientFactory.CreateClient("OpenAI");
        var imageModel = _config["OpenAI:ImageModel"] ?? "gpt-image-1";

        var debug = new ConceptImageGenerationDebugInfo();

        var footprintAnalysis = await TryAnalyzeFootprintAsync(
            client,
            apiKey,
            finalPrompt,
            shapeImageUrl,
            ct,
            debug);

        var refineOutcome = await TryRefinePromptAsync(
            client,
            apiKey,
            finalPrompt,
            shapeImageUrl,
            footprintAnalysis,
            ct,
            debug);

        var promptForImage = refineOutcome.Prompt;

        // Always use the generations endpoint. The shape reference URL is embedded
        // in the text prompt itself (same approach as ChatGPT web interface).
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/images/generations");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var payload = new
        {
            model = imageModel,
            prompt = promptForImage,
            size,
            n = 1,
            output_format = "png"
        };

        req.Content = new StringContent(
            JsonSerializer.Serialize(payload, JsonOptions),
            Encoding.UTF8,
            "application/json"
        );

        using var resp = await client.SendAsync(req, ct);
        var raw = await resp.Content.ReadAsStringAsync(ct);

        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"OpenAI error {(int)resp.StatusCode}: {raw}");

        using var doc = JsonDocument.Parse(raw);

        var b64 = doc.RootElement
            .GetProperty("data")[0]
            .GetProperty("b64_json")
            .GetString();

        if (string.IsNullOrWhiteSpace(b64))
            throw new InvalidOperationException("Ingen bild returnerades (b64_json saknas).");

        return new ConceptImageGenerationResult
        {
            ImageDataUrl = $"data:image/png;base64,{b64}",
            OriginalPrompt = finalPrompt,
            PromptUsedForImage = promptForImage,
            RefinedPrompt = refineOutcome.Applied ? promptForImage : null,
            Debug = debug
        };
    }

    private async Task<FootprintVisionOutcome?> TryAnalyzeFootprintAsync(
        HttpClient client,
        string apiKey,
        string originalPrompt,
        string? shapeImageUrl,
        CancellationToken ct,
        ConceptImageGenerationDebugInfo debug)
    {
        debug.FootprintVisionEnabled = ParseBool(_config["OpenAI:UseFootprintVisionAnalyzer"], defaultValue: true);
        debug.FootprintVisionModel =
            _config["OpenAI:FootprintVisionModel"] ??
            _config["OpenAI:ConceptPromptRefinerModel"] ??
            "gpt-4.1-mini";

        if (!debug.FootprintVisionEnabled || string.IsNullOrWhiteSpace(shapeImageUrl))
            return null;

        try
        {
            var result = await AnalyzeFootprintAsync(client, apiKey, debug.FootprintVisionModel, originalPrompt, shapeImageUrl, ct);
            debug.FootprintVisionApplied = result is not null;
            debug.FootprintAnalysisJson = result?.Json;
            return result;
        }
        catch (Exception ex)
        {
            debug.FootprintVisionApplied = false;
            debug.FootprintVisionError = ex.Message;
            Console.WriteLine($"[OpenAiImageService] Footprint analyzer failed ({debug.FootprintVisionModel}): {ex.Message}");
            return null;
        }
    }

    private async Task<PromptRefineOutcome> TryRefinePromptAsync(
        HttpClient client,
        string apiKey,
        string originalPrompt,
        string? shapeImageUrl,
        FootprintVisionOutcome? footprintAnalysis,
        CancellationToken ct,
        ConceptImageGenerationDebugInfo debug)
    {
        debug.PromptRefinerEnabled = ParseBool(_config["OpenAI:UsePromptRefiner"], defaultValue: true);
        debug.PromptRefinerModel = _config["OpenAI:ConceptPromptRefinerModel"] ?? "gpt-4.1-mini";

        if (!debug.PromptRefinerEnabled)
        {
            debug.PromptRefinerApplied = false;
            return new PromptRefineOutcome(originalPrompt, applied: false);
        }

        try
        {
            var refined = await RefinePromptAsync(
                client,
                apiKey,
                debug.PromptRefinerModel,
                originalPrompt,
                shapeImageUrl,
                footprintAnalysis,
                ct);

            var applied = !string.Equals(refined, originalPrompt, StringComparison.Ordinal);
            debug.PromptRefinerApplied = applied;

            return new PromptRefineOutcome(refined, applied);
        }
        catch (Exception ex)
        {
            debug.PromptRefinerApplied = false;
            debug.PromptRefinerError = ex.Message;
            Console.WriteLine($"[OpenAiImageService] Prompt refiner failed ({debug.PromptRefinerModel}): {ex.Message}");
            return new PromptRefineOutcome(originalPrompt, applied: false);
        }
    }

    private static bool ParseBool(string? raw, bool defaultValue)
    {
        return bool.TryParse(raw, out var parsed) ? parsed : defaultValue;
    }

    private async Task<FootprintVisionOutcome?> AnalyzeFootprintAsync(
        HttpClient client,
        string apiKey,
        string model,
        string originalPrompt,
        string shapeImageUrl,
        CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var analysisPrompt = """
Analyze the provided house footprint/silhouette reference image and return ONLY valid JSON.

Purpose:
- This JSON will be used to rewrite an image-generation prompt so the generated house massing matches the footprint shape.

Requirements:
- Infer the footprint shape from the image only.
- Focus on exterior footprint geometry (not materials/background).
- If shape is U-shaped, keep the courtyard/void OPEN.
- If shape is L-shaped, keep the notch/inner corner OPEN.
- Detect likely orientation/opening direction if visible.
- Be concise but explicit.

Return JSON with this schema exactly (all keys present; use null when unknown):
{{
  "shapeType": "rectangle|square|lshape|ushape|other",
  "aspectRatio": number,
  "outerContourDescription": "string",
  "innerVoidDescription": "string|null",
  "openingDirection": "up|down|left|right|unknown",
  "orientationNotes": "string|null",
  "geometryConstraints": ["string"],
  "negativeConstraints": ["string"],
  "normalizedOutline": [{{"x": number, "y": number}}],
  "normalizedVoids": [[{{"x": number, "y": number}}]],
  "confidence": number
}}

User design prompt context (optional, for terminology only):
""" + "\n" + originalPrompt;

        var payload = new
        {
            model,
            temperature = 0.0,
            max_tokens = 900,
            messages = new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = analysisPrompt },
                        new { type = "image_url", image_url = new { url = shapeImageUrl, detail = "high" } }
                    }
                }
            }
        };

        req.Content = new StringContent(
            JsonSerializer.Serialize(payload, JsonOptions),
            Encoding.UTF8,
            "application/json");

        using var resp = await client.SendAsync(req, ct);
        var raw = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Footprint analyzer error {(int)resp.StatusCode}: {raw}");

        var content = ExtractChatCompletionText(raw);
        if (string.IsNullOrWhiteSpace(content))
            return null;

        var json = ExtractJsonObject(content);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var doc = JsonDocument.Parse(json);
        var pretty = JsonSerializer.Serialize(doc.RootElement, PrettyJsonOptions);

        return new FootprintVisionOutcome(pretty);
    }

    private async Task<string> RefinePromptAsync(
        HttpClient client,
        string apiKey,
        string model,
        string originalPrompt,
        string? shapeImageUrl,
        FootprintVisionOutcome? footprintAnalysis,
        CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var systemPrompt = """
You rewrite house-render prompts for an image generation model.

Goal: preserve the user's style intent while making the footprint/massing constraints explicit and hard to misinterpret.

Rules:
- Return ONLY the rewritten prompt as plain text (no markdown, no quotes).
- Preserve the original language if possible.
- Keep the camera/setup/render constraints.
- Keep any "Reference silhouette image URL" line intact if present.
- If structured footprint JSON is provided, use it as the highest-priority geometric constraint.
- Translate the footprint JSON into explicit massing constraints and concise negative constraints.
- If the footprint is L-shaped or U-shaped, explicitly enforce:
  - the outer massing must visibly match the silhouette footprint
  - no filling in the inner void/notch/courtyard
  - no extra wings
  - no mirroring unless explicitly allowed
""";

        var footprintSection = footprintAnalysis is not null
            ? $"Footprint analysis JSON (highest-priority geometry source):\n{footprintAnalysis.Json}"
            : $"No structured footprint JSON available. Use shape hints below and preserve the silhouette cue.\n{GetShapeRefinerHints(originalPrompt, shapeImageUrl)}";

        var userPrompt = $"""
Rewrite this prompt for better compliance with the requested footprint shape.

{footprintSection}

Original prompt:
{originalPrompt}
""";

        var payload = new
        {
            model,
            temperature = 0.2,
            max_tokens = 900,
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        req.Content = new StringContent(
            JsonSerializer.Serialize(payload, JsonOptions),
            Encoding.UTF8,
            "application/json");

        using var resp = await client.SendAsync(req, ct);
        var raw = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Prompt refiner error {(int)resp.StatusCode}: {raw}");

        var content = ExtractChatCompletionText(raw)?.Trim();
        if (string.IsNullOrWhiteSpace(content))
            return originalPrompt;

        content = StripCodeFence(content);
        return string.IsNullOrWhiteSpace(content) ? originalPrompt : content;
    }

    private static string? ExtractChatCompletionText(string raw)
    {
        using var doc = JsonDocument.Parse(raw);

        if (!doc.RootElement.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
            return null;

        var message = choices[0].GetProperty("message");
        if (!message.TryGetProperty("content", out var contentProp))
            return null;

        return contentProp.ValueKind switch
        {
            JsonValueKind.String => contentProp.GetString(),
            JsonValueKind.Array => string.Join("\n", contentProp
                .EnumerateArray()
                .Where(x => x.TryGetProperty("type", out var t) && t.GetString() == "text")
                .Select(x => x.TryGetProperty("text", out var txt) ? txt.GetString() : null)
                .Where(x => !string.IsNullOrWhiteSpace(x))),
            _ => null
        };
    }

    private static string StripCodeFence(string content)
    {
        if (!content.StartsWith("```", StringComparison.Ordinal))
            return content;

        var firstNewline = content.IndexOf('\n');
        var lastFence = content.LastIndexOf("```", StringComparison.Ordinal);
        if (firstNewline > 0 && lastFence > firstNewline)
            return content[(firstNewline + 1)..lastFence].Trim();

        return content;
    }

    private static string? ExtractJsonObject(string content)
    {
        content = StripCodeFence(content).Trim();

        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        if (start < 0 || end <= start)
            return null;

        return content[start..(end + 1)];
    }

    private static string GetShapeRefinerHints(string originalPrompt, string? shapeImageUrl)
    {
        var prompt = originalPrompt.ToLowerInvariant();
        var url = (shapeImageUrl ?? string.Empty).ToLowerInvariant();

        if (prompt.Contains("u-shaped") || prompt.Contains("u-form") || url.Contains("updateu") || url.Contains("ushape"))
        {
            return """
- U-shape: preserve a clearly open central courtyard/void.
- Do NOT close the U into a rectangle.
- The two side wings should remain parallel and readable in the exterior massing.
- The opening direction should remain consistent with the requested silhouette reference.
""";
        }

        if (prompt.Contains("l-shaped") || prompt.Contains("l-form") || prompt.Contains("lshape") || url.Contains("lshape"))
        {
            return """
- L-shape: preserve a clear inner corner/notch.
- Do NOT expand the massing into a rectangle.
- Both legs of the L must be visible in the final exterior massing.
- Keep the orientation consistent with the reference silhouette.
""";
        }

        if (prompt.Contains("square") || url.Contains("squareshape"))
        {
            return """
- Square footprint: keep the volume compact and near-equal in width/depth.
- Avoid elongated rectangular proportions.
""";
        }

        if (prompt.Contains("rectangle") || url.Contains("rectangelshape"))
        {
            return """
- Rectangular footprint: keep a clear elongated rectangle.
- Avoid L/U offsets, courtyards, or extra protruding wings.
""";
        }

        return "- Preserve the explicit footprint cue and silhouette reference as the highest-priority geometric constraint.";
    }

    private sealed class FootprintVisionOutcome
    {
        public FootprintVisionOutcome(string json)
        {
            Json = json;
        }

        public string Json { get; }
    }

    private sealed class PromptRefineOutcome
    {
        public PromptRefineOutcome(string prompt, bool applied)
        {
            Prompt = prompt;
            Applied = applied;
        }

        public string Prompt { get; }
        public bool Applied { get; }
    }
}
