using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.House3D.Interfaces;
using ConstructAI.Application.House3D.Models;
using ConstructAI.Infrastructure.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Infrastructure.House3D;

/// <summary>
/// Step 1: Analyzes the exterior house image using Claude and returns a structured GeneratedPrompt.
/// Only the exterior image is sent to Claude — house shape is locked by user choice downstream.
/// Uses the Claude3DPrompt API key for deterministic image analysis.
/// </summary>
public sealed class Claude3DPromptAnalysisService : IClaude3DPromptService
{
    private const string AnthropicEndpoint = "https://api.anthropic.com/v1/messages";
    private const string AnthropicVersion  = "2023-06-01";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<Claude3DPromptAnalysisService> _logger;
    private readonly string _apiKey;
    private readonly string _model;

    public Claude3DPromptAnalysisService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<Claude3DPromptAnalysisService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _apiKey = configuration["Claude3DPrompt:ApiKey"]
            ?? throw new InvalidOperationException("Claude3DPrompt:ApiKey saknas i konfigurationen.");
        _model = configuration["Claude3DPrompt:PromptModel"] ?? "claude-sonnet-4-6";
    }

    /// <summary>
    /// Analyzes the exterior image to extract visual/material properties.
    /// If plattaImage.Base64 is non-empty, it is also sent so Claude can extract
    /// L-shape notch proportions (lshapeProportions.innerX / innerY).
    /// The floorPlanImage parameter is accepted for interface compatibility but not used.
    /// </summary>
    public async Task<GeneratedPrompt> AnalyzeImagesAsync(
        CloudinaryImage exteriorImage,
        CloudinaryImage plattaImage,
        CloudinaryImage floorPlanImage,
        string imagenPrompt = "",
        CancellationToken ct = default)
    {
        var hasPlatta = !string.IsNullOrEmpty(plattaImage.Base64);
        _logger.LogInformation(
            "Step 1: Analyzing exterior image with model {Model} (platta={HasPlatta}, hasImagenPrompt={HasPrompt})",
            _model, hasPlatta, !string.IsNullOrWhiteSpace(imagenPrompt));
        _logger.LogInformation("Step 1: Exterior image ({Bytes} base64 chars)", exteriorImage.Base64.Length);

        var seed = ComputeDeterministicSeed(exteriorImage);

        var contentParts = BuildContentParts(exteriorImage, hasPlatta ? plattaImage : null, imagenPrompt);
        var payload      = BuildPayload(contentParts, seed);

        var raw = await PostToAnthropicAsync(payload, ct);

        _logger.LogInformation("Step 1 raw response length: {Length} chars", raw.Length);
        _logger.LogDebug("Step 1 raw response: {Raw}", raw.Length > 2000 ? raw[..2000] + "…" : raw);

        return ParseGeneratedPrompt(raw);
    }

    private static List<object> BuildContentParts(CloudinaryImage exteriorImage, CloudinaryImage? plattaImage, string imagenPrompt = "")
    {
        static object ImageBlock(CloudinaryImage img) => new
        {
            type   = "image",
            source = new { type = "base64", media_type = img.MediaType, data = img.Base64 }
        };

        var parts = new List<object>();

        if (!string.IsNullOrWhiteSpace(imagenPrompt))
        {
            parts.Add(new { type = "text", text = $"The following prompt was used to generate this concept image: \"{imagenPrompt}\". Use this as the primary source for facade material, color, and architectural style. Correct the analysis if the rendered image deviates from this description." });
        }

        parts.Add(new { type = "text", text = "Exteriörbild av huset:" });
        parts.Add(ImageBlock(exteriorImage));

        if (plattaImage is not null)
        {
            parts.Add(new { type = "text", text = "Husplattabild (grundplatta/bottenplatta) — används för att bestämma L-formens proportioner:" });
            parts.Add(ImageBlock(plattaImage));
        }

        parts.Add(new { type = "text", text = "Analysera bilden/bilderna och returnera ENBART ett giltigt JSON-objekt." });
        return parts;
    }

    private object BuildPayload(List<object> contentParts, int seed)
    {
        var payload = new Dictionary<string, object>
        {
            ["model"]      = _model,
            ["max_tokens"] = 2048,
            ["system"]     = SystemPrompt,
            ["messages"]   = new[] { new { role = "user", content = contentParts } }
        };

        // Determinism via sampling stöds bara på äldre modeller — fr.o.m. opus-4-7
        // är temperature/top_p/top_k borttagna och ger 400. top_p utelämnas alltid:
        // temperature + top_p ihop avvisas redan av claude-sonnet-4-6.
        if (AnthropicSamplingSupport.SupportsSamplingParams(_model))
        {
            payload["temperature"] = 0;
            payload["top_k"]       = 1;
        }

        return payload;
    }

    private async Task<string> PostToAnthropicAsync(object payload, CancellationToken ct)
    {
        using var client = _httpClientFactory.CreateClient("Anthropic3DPrompt");
        using var req    = new HttpRequestMessage(HttpMethod.Post, AnthropicEndpoint);
        req.Headers.Add("x-api-key", _apiKey);
        req.Headers.Add("anthropic-version", AnthropicVersion);

        var body = JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        req.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var res     = await client.SendAsync(req, ct);
        var       resBody = await res.Content.ReadAsStringAsync(ct);

        if (!res.IsSuccessStatusCode)
        {
            _logger.LogError("Anthropic API error {Status}: {Body}", (int)res.StatusCode, resBody);
            throw new InvalidOperationException(
                $"Anthropic API misslyckades (step 1): {(int)res.StatusCode} {res.ReasonPhrase}\n{resBody}");
        }

        using var doc        = JsonDocument.Parse(resBody);
        var       contentArr = doc.RootElement.GetProperty("content");
        if (contentArr.GetArrayLength() == 0)
            throw new InvalidOperationException("Anthropic svarade utan content (step 1).");

        return contentArr[0].GetProperty("text").GetString()?.Trim() ?? "";
    }

    private GeneratedPrompt ParseGeneratedPrompt(string raw)
    {
        var json = ExtractJsonObject(StripCodeFences(raw));
        try
        {
            var opts   = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var result = JsonSerializer.Deserialize<GeneratedPrompt>(json, opts);
            if (result is null)
                throw new InvalidOperationException("Deserialisering returnerade null.");

            ValidateGeneratedPrompt(result);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kunde inte parsa GeneratedPrompt från Claude. Råsvar:\n{Raw}", raw);
            throw new InvalidOperationException(
                $"Kunde inte parsa GeneratedPrompt (step 1): {ex.Message}\nRåsvar: {raw[..Math.Min(raw.Length, 500)]}");
        }
    }

    private static void ValidateGeneratedPrompt(GeneratedPrompt prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt.Facade?.ColorHex))
            throw new InvalidOperationException(
                "Stage 1 misslyckades: facade.colorHex saknas — exteriörbilden analyserades inte korrekt.");

        var facades = prompt.Windows?.Facades;
        if (facades is null ||
            (facades.Front.Count == 0 && facades.Back.Count == 0 &&
             facades.Left.Count  == 0 && facades.Right.Count == 0))
            throw new InvalidOperationException(
                "Stage 1 misslyckades: windows.facades är tomma — fönsteranalysen misslyckades.");
    }

    private static int ComputeDeterministicSeed(CloudinaryImage exterior)
    {
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(exterior.Base64));
        return Math.Abs(BitConverter.ToInt32(hashBytes, 0));
    }

    private static string StripCodeFences(string s)
    {
        s = s.Trim();
        if (!s.StartsWith("```")) return s;
        var firstNewline = s.IndexOf('\n');
        var lastFence    = s.LastIndexOf("```", StringComparison.Ordinal);
        if (firstNewline > 0 && lastFence > firstNewline)
            return s.Substring(firstNewline + 1, lastFence - firstNewline - 1).Trim();
        return s;
    }

    private static string ExtractJsonObject(string s)
    {
        s = s.Trim();
        var start = s.IndexOf('{');
        var end   = s.LastIndexOf('}');
        if (start >= 0 && end > start)
            return s.Substring(start, end - start + 1).Trim();
        return s;
    }

    private const string SystemPrompt =
        """
        You are an expert architectural analyst. Analyze the exterior image of a house and return ONLY
        a valid JSON object — no markdown, no explanation.

        JSON structure (follow exactly):
        {
          "architecturalStyle": "string — e.g. scandinavian_modern, contemporary, traditional",
          "dimensions": {
            "widthRatio": 1.5,
            "depthRatio": 1.0,
            "heightRatio": 0.8,
            "floors": 2
          },
          "facade": {
            "material": "wood|plaster|brick|concrete|metal",
            "colorHex": "#rrggbb",
            "orientation": "vertical|horizontal|",
            "isSmooth": true
          },
          "roof": {
            "type": "gabled|hip|flat|shed",
            "material": "metal|tile|asphalt|concrete",
            "colorHex": "#rrggbb",
            "pitchDegrees": 35
          },
          "windows": {
            "shape": "rectangular|square|horizontal|vertical",
            "casingMaterial": "wood|metal|none",
            "casingColorHex": "#rrggbb",
            "facades": {
              "front": [
                { "xRel": 0.25, "yFloor": 0, "widthRel": 0.13, "heightRel": 0.45 }
              ],
              "back":  [],
              "left":  [],
              "right": []
            }
          },
          "door": {
            "side": "front|back|left|right",
            "material": "wood|metal|glass",
            "colorHex": "#rrggbb",
            "hasCanopy": false
          },
          "extras": {
            "hasChimney": false,
            "hasGutters": true,
            "hasBalcony": false
          },
          "lshapeProportions": null
        }

        L-shape proportion rules (lshapeProportions):
        - Include this field ONLY when a foundation/slab image is provided AND the house is L-shaped.
        - innerX: normalized X position of the inner concave corner (0.0 = left edge, 1.0 = right edge).
          This is where the notch starts horizontally — wing width = (1 - innerX) × total width.
        - innerY: normalized Y position of the inner concave corner (0.0 = front edge, 1.0 = back edge).
          This is where the main bar ends — main bar depth = (1 - innerY) × total depth.
        - Measure these from the slab image: find the concave (inner) corner of the L, divide its
          X-distance by total width and Y-distance by total depth.
        - Valid range: 0.2–0.8 for both values. Typical values: innerX 0.35–0.55, innerY 0.45–0.65.
        - If no slab image is provided, set lshapeProportions to null.

        Window placement rules (windows.facades):
        - yFloor: 0 = ground floor, 1 = first upper floor, 2 = second upper floor.
        - xRel: horizontal center of window, 0.0 = left edge of facade, 1.0 = right edge.
        - widthRel: window width as fraction of facade width (typical range 0.08–0.25).
        - heightRel: window height as fraction of floor height (typical range 0.35–0.65).
        - Analyze the image carefully to find actual window positions on each visible facade.
        - For facades NOT visible in the image, generate architecturally plausible defaults
          based on the visible facade pattern and style.
        - Every occupied floor on every facade must have at least one window entry.
        - Windows must not overlap: ensure xRel gaps are greater than each window's widthRel.

        Facade rules:
        - facade.material: identify the dominant cladding material covering the whole building.
        - facade.orientation: set "vertical" or "horizontal" only for wood cladding; use "" otherwise.
        - facade.isSmooth: true for render/plaster/metal, false for brick/rough stone/textured wood.

        General rules:
        - All colorHex values MUST be lowercase #rrggbb format (6 hex digits).
        - Return ONLY the JSON object — no markdown code blocks, no text before or after.
        - If a generation prompt is provided before the image, prioritize it as the authoritative source for facade material (wood/plaster/brick/concrete/metal), colors, and architectural style. Correct any deviation the rendered image shows relative to that prompt.
        """;
}
