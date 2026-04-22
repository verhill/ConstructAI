using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Models.House3D;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Infrastructure.Anthropic;

/// <summary>
/// Step 1: Analyzes three house images using Claude and returns a structured GeneratedPrompt.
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

    public async Task<GeneratedPrompt> AnalyzeImagesAsync(
        CloudinaryImage exteriorImage,
        CloudinaryImage plattaImage,
        CloudinaryImage floorPlanImage,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Step 1: Analyzing house images with model {Model}", _model);
        _logger.LogInformation("Step 1: Exterior image included ({Bytes} base64 chars)", exteriorImage.Base64.Length);
        _logger.LogInformation("Step 1: Platta image included ({Bytes} base64 chars)", plattaImage.Base64.Length);
        _logger.LogInformation("Step 1: Floor plan image included ({Bytes} base64 chars)", floorPlanImage.Base64.Length);

        var seed = ComputeDeterministicSeed(exteriorImage, plattaImage, floorPlanImage);

        var contentParts = BuildContentParts(exteriorImage, plattaImage, floorPlanImage);
        var payload = BuildPayload(contentParts, seed);

        var raw = await PostToAnthropicAsync(payload, ct);

        _logger.LogInformation("Step 1 raw response length: {Length} chars", raw.Length);
        _logger.LogDebug("Step 1 raw response: {Raw}", raw.Length > 2000 ? raw[..2000] + "…" : raw);

        return ParseGeneratedPrompt(raw);
    }

    private static List<object> BuildContentParts(
        CloudinaryImage exteriorImage,
        CloudinaryImage plattaImage,
        CloudinaryImage floorPlanImage)
    {
        static object ImageBlock(CloudinaryImage img) => new
        {
            type   = "image",
            source = new { type = "base64", media_type = img.MediaType, data = img.Base64 }
        };

        return
        [
            new { type = "text", text = "Husets exteriör (fasad/utsida):" },
            ImageBlock(exteriorImage),
            new { type = "text", text = "Husplatta/grund (foundation slab / concrete base):" },
            ImageBlock(plattaImage),
            new { type = "text", text = "Planlösning (floor plan — top-down view of rooms and walls):" },
            ImageBlock(floorPlanImage),
            new { type = "text", text = "Analysera de tre bilderna ovan och returnera ENBART ett giltigt JSON-objekt." },
        ];
    }

    private object BuildPayload(List<object> contentParts, int seed)
    {
        return new
        {
            model      = _model,
            max_tokens = 2048,
            temperature = 0,
            top_p      = 1,
            top_k      = 1,
            system     = SystemPrompt,
            messages   = new[] { new { role = "user", content = contentParts } }
        };
    }

    private async Task<string> PostToAnthropicAsync(object payload, CancellationToken ct)
    {
        using var client = _httpClientFactory.CreateClient("Anthropic3DPrompt");
        using var req = new HttpRequestMessage(HttpMethod.Post, AnthropicEndpoint);
        req.Headers.Add("x-api-key", _apiKey);
        req.Headers.Add("anthropic-version", AnthropicVersion);

        var body = JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        req.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var res = await client.SendAsync(req, ct);
        var resBody = await res.Content.ReadAsStringAsync(ct);

        if (!res.IsSuccessStatusCode)
        {
            _logger.LogError("Anthropic API error {Status}: {Body}", (int)res.StatusCode, resBody);
            throw new InvalidOperationException(
                $"Anthropic API misslyckades (step 1): {(int)res.StatusCode} {res.ReasonPhrase}\n{resBody}");
        }

        using var doc = JsonDocument.Parse(resBody);
        var contentArr = doc.RootElement.GetProperty("content");
        if (contentArr.GetArrayLength() == 0)
            throw new InvalidOperationException("Anthropic svarade utan content (step 1).");

        return contentArr[0].GetProperty("text").GetString()?.Trim() ?? "";
    }

    private GeneratedPrompt ParseGeneratedPrompt(string raw)
    {
        var json = ExtractJsonObject(StripCodeFences(raw));
        try
        {
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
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
        if (string.IsNullOrWhiteSpace(prompt.FloorPlan?.Shape))
            throw new InvalidOperationException(
                "Stage 1 misslyckades: floorPlan.shape saknas — husplattan analyserades inte korrekt.");

        if (string.IsNullOrWhiteSpace(prompt.Facade?.ColorPrimary))
            throw new InvalidOperationException(
                "Stage 1 misslyckades: facade.colorPrimary saknas — exteriörbilden analyserades inte korrekt.");

        if (prompt.Windows?.TotalCount is null or 0)
            throw new InvalidOperationException(
                "Stage 1 misslyckades: windows.totalCount är 0 — planlösningen analyserades inte korrekt.");
    }

    // Seed is derived from actual image content (not URLs) for true determinism.
    private static int ComputeDeterministicSeed(
        CloudinaryImage exterior, CloudinaryImage platta, CloudinaryImage floorPlan)
    {
        var hashBytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(exterior.Base64 + platta.Base64 + floorPlan.Base64));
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
        You are an expert architectural analyst and 3D modeling prompt engineer. Analyze the three provided images (house exterior, foundation/platta, floor plan) and return ONLY a valid JSON object — no markdown, no explanation.

        The JSON must follow this exact structure:
        {
          "architecturalStyle": "string — e.g. scandinavian_modern, contemporary, traditional",
          "dimensions": {
            "widthRatio": 1.5,
            "depthRatio": 1.0,
            "heightRatio": 0.8,
            "floors": 2
          },
          "facade": {
            "primaryMaterial": "string — e.g. wood, brick, plaster, concrete",
            "secondaryMaterial": "string",
            "colorPrimary": "#rrggbb",
            "colorSecondary": "#rrggbb"
          },
          "roof": {
            "type": "gable|hip|flat|mansard|shed|gambrel",
            "material": "string — e.g. tile, metal, asphalt_shingles",
            "color": "#rrggbb",
            "pitchDegrees": 35.0
          },
          "windows": {
            "style": "string — e.g. casement, double_hung, fixed",
            "totalCount": 8,
            "frameColor": "#rrggbb"
          },
          "doors": {
            "frontStyle": "string — e.g. single_panel, double_panel, glass",
            "color": "#rrggbb"
          },
          "foundation": {
            "type": "string — e.g. concrete_slab, crawl_space, basement",
            "visibleHeightCm": 30.0
          },
          "floorPlan": {
            "shape": "rectangle|l_shape|u_shape|t_shape|irregular",
            "roomCount": 6,
            "hasGarage": false,
            "totalSqmEstimate": 150.0
          },
          "lighting": {
            "timeOfDay": "morning|midday|afternoon|golden_hour|dusk",
            "shadowDirection": "north|northeast|east|southeast|south|southwest|west|northwest"
          },
          "specialFeatures": ["feature1", "feature2"],
          "threejsModelingNotes": "Describe volumes explicitly. Example: 'Two rectangular volumes: main wing 3x1 units running east-west, smaller wing 1.5x1 units attached to east end running north-south. Junction at east face of main wing, centered on depth. Roof valley where smaller wing meets main wing slope.' Include: number of volumes, their relative dimensions and orientation, junction/attachment points, and any roof valley lines."
        }

        Rules:
        - All color values MUST be lowercase hex (#rrggbb format)
        - All ratio values are relative proportions (1.0 = baseline)
        - Return ONLY the JSON object — no markdown code blocks, no explanations
        """;
}
