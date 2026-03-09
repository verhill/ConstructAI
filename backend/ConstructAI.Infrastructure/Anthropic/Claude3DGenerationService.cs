using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Models.House3D;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Infrastructure.Anthropic;

/// <summary>
/// Step 2: Takes base64 images + GeneratedPrompt → returns a fully-specified House3DModel
/// with Three.js scene data. Uses the Claude3D API key.
/// </summary>
public sealed class Claude3DGenerationService : IClaude3DGenerationService
{
    private const string AnthropicEndpoint = "https://api.anthropic.com/v1/messages";
    private const string AnthropicVersion  = "2023-06-01";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<Claude3DGenerationService> _logger;
    private readonly string _apiKey;
    private readonly string _model;

    public Claude3DGenerationService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<Claude3DGenerationService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _apiKey = configuration["Claude3D:ApiKey"]
            ?? throw new InvalidOperationException("Claude3D:ApiKey saknas i konfigurationen.");
        _model = configuration["Claude3D:3DModel"] ?? "claude-sonnet-4-6";
    }

    public async Task<House3DModel> GenerateModelAsync(
        IReadOnlyList<CloudinaryImage> images,
        GeneratedPrompt prompt,
        string exteriorUrl,
        string plattaUrl,
        string floorPlanUrl,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Step 2: Generating Three.js scene with model {Model}", _model);

        var seed = ComputeDeterministicSeed(exteriorUrl, plattaUrl, floorPlanUrl);
        var promptJson = JsonSerializer.Serialize(prompt, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        });

        var contentParts = BuildContentParts(images, promptJson);
        var payload = BuildPayload(contentParts, seed);

        var raw = await PostToAnthropicAsync(payload, ct);

        _logger.LogInformation("Step 2 raw response length: {Length} chars", raw.Length);
        _logger.LogDebug("Step 2 raw response: {Raw}", raw.Length > 2000 ? raw[..2000] + "…" : raw);

        var model = ParseHouse3DModel(raw);
        model.ModelHash = ComputeModelHash(model.Meshes);

        _logger.LogInformation("Step 2 complete. ModelHash: {Hash}", model.ModelHash);
        return model;
    }

    private static List<object> BuildContentParts(IReadOnlyList<CloudinaryImage> images, string promptJson)
    {
        var labels = new[] { "Husets exteriör (fasad/utsida):", "Husplatta/grund:", "Planlösning (floor plan):" };
        var parts = new List<object>();

        for (var i = 0; i < images.Count && i < labels.Length; i++)
        {
            parts.Add(new { type = "text", text = labels[i] });
            parts.Add(new
            {
                type   = "image",
                source = new
                {
                    type       = "base64",
                    media_type = images[i].MediaType,
                    data       = images[i].Base64
                }
            });
        }

        parts.Add(new
        {
            type = "text",
            text = $"Architectural specification JSON (from image analysis):\n{promptJson}\n\nGenerate the Three.js scene JSON. Return ONLY the JSON object."
        });

        return parts;
    }

    private object BuildPayload(List<object> contentParts, int seed)
    {
        return new
        {
            model       = _model,
            max_tokens  = 8192,
            temperature = 0,
            top_p       = 1,
            top_k       = 1,
            system      = SystemPrompt,
            messages    = new[] { new { role = "user", content = contentParts } }
        };
    }

    private async Task<string> PostToAnthropicAsync(object payload, CancellationToken ct)
    {
        using var client = _httpClientFactory.CreateClient("Anthropic3D");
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
                $"Anthropic API misslyckades (step 2): {(int)res.StatusCode} {res.ReasonPhrase}\n{resBody}");
        }

        using var doc = JsonDocument.Parse(resBody);
        var contentArr = doc.RootElement.GetProperty("content");
        if (contentArr.GetArrayLength() == 0)
            throw new InvalidOperationException("Anthropic svarade utan content (step 2).");

        return contentArr[0].GetProperty("text").GetString()?.Trim() ?? "";
    }

    private House3DModel ParseHouse3DModel(string raw)
    {
        var json = ExtractJsonObject(StripCodeFences(raw));
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var model = new House3DModel
            {
                SceneSetup         = ParseSceneSetup(root),
                Lights             = ParseLights(root),
                Meshes             = ParseMeshes(root),
                CompleteThreejsCode = GetString(root, "completeThreejsCode")
            };

            return model;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kunde inte parsa House3DModel från Claude. Råsvar:\n{Raw}", raw);
            throw new InvalidOperationException(
                $"Kunde inte parsa House3DModel (step 2): {ex.Message}\nRåsvar: {raw[..Math.Min(raw.Length, 500)]}");
        }
    }

    private static SceneSetupSpec ParseSceneSetup(JsonElement root)
    {
        if (!root.TryGetProperty("sceneSetup", out var el))
            return new SceneSetupSpec();

        return new SceneSetupSpec
        {
            BackgroundColor = GetString(el, "backgroundColor", "#87ceeb"),
            CameraPosition  = ParseDoubleArray(el, "cameraPosition") ?? [15, 10, 15],
            CameraTarget    = ParseDoubleArray(el, "cameraTarget")   ?? [0, 3, 0]
        };
    }

    private static List<LightSpec> ParseLights(JsonElement root)
    {
        var list = new List<LightSpec>();
        if (!root.TryGetProperty("lights", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var el in arr.EnumerateArray())
        {
            list.Add(new LightSpec
            {
                Type       = GetString(el, "type", "DirectionalLight"),
                Color      = GetString(el, "color", "#ffffff"),
                Intensity  = GetDouble(el, "intensity", 1.0),
                Position   = ParseDoubleArray(el, "position") ?? [10, 20, 10],
                CastShadow = GetBool(el, "castShadow", true)
            });
        }

        return list;
    }

    private static List<MeshSpec> ParseMeshes(JsonElement root)
    {
        var list = new List<MeshSpec>();
        if (!root.TryGetProperty("meshes", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var el in arr.EnumerateArray())
        {
            list.Add(new MeshSpec
            {
                Name          = GetString(el, "name"),
                Geometry      = ParseGeometry(el),
                Material      = ParseMaterial(el),
                Position      = ParseDoubleArray(el, "position")     ?? [0, 0, 0],
                Rotation      = ParseDoubleArray(el, "rotation")     ?? [0, 0, 0],
                CastShadow    = GetBool(el, "castShadow", true),
                ReceiveShadow = GetBool(el, "receiveShadow", true)
            });
        }

        // Sort meshes alphabetically by name for determinism
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));
        return list;
    }

    private static GeometrySpec ParseGeometry(JsonElement meshEl)
    {
        if (!meshEl.TryGetProperty("geometry", out var el))
            return new GeometrySpec();

        JsonNode? paramsNode = null;
        if (el.TryGetProperty("params", out var paramsEl))
        {
            paramsNode = JsonNode.Parse(paramsEl.GetRawText());
        }

        return new GeometrySpec
        {
            Type   = GetString(el, "type", "BoxGeometry"),
            Params = paramsNode
        };
    }

    private static MaterialSpec ParseMaterial(JsonElement meshEl)
    {
        if (!meshEl.TryGetProperty("material", out var el))
            return new MaterialSpec();

        return new MaterialSpec
        {
            Type        = GetString(el, "type", "MeshStandardMaterial"),
            Color       = GetString(el, "color", "#ffffff"),
            Roughness   = GetDouble(el, "roughness", 0.8),
            Metalness   = GetDouble(el, "metalness", 0.0),
            Transparent = GetBool(el, "transparent", false),
            Opacity     = GetDouble(el, "opacity", 1.0)
        };
    }

    private static string ComputeModelHash(List<MeshSpec> meshes)
    {
        var payload = JsonSerializer.Serialize(meshes, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }

    private static int ComputeDeterministicSeed(string exteriorUrl, string plattaUrl, string floorPlanUrl)
    {
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(exteriorUrl + plattaUrl + floorPlanUrl));
        return Math.Abs(BitConverter.ToInt32(hashBytes, 0));
    }

    // ── JSON helpers ─────────────────────────────────────────────────────────────

    private static string GetString(JsonElement el, string key, string fallback = "")
    {
        if (!el.TryGetProperty(key, out var val)) return fallback;
        return val.ValueKind == JsonValueKind.String ? val.GetString() ?? fallback : fallback;
    }

    private static double GetDouble(JsonElement el, string key, double fallback)
    {
        if (!el.TryGetProperty(key, out var val)) return fallback;
        return val.ValueKind == JsonValueKind.Number ? val.GetDouble() : fallback;
    }

    private static bool GetBool(JsonElement el, string key, bool fallback)
    {
        if (!el.TryGetProperty(key, out var val)) return fallback;
        return val.ValueKind is JsonValueKind.True or JsonValueKind.False ? val.GetBoolean() : fallback;
    }

    private static double[]? ParseDoubleArray(JsonElement el, string key)
    {
        if (!el.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return null;

        var result = new List<double>();
        foreach (var item in arr.EnumerateArray())
            if (item.ValueKind == JsonValueKind.Number)
                result.Add(item.GetDouble());

        return result.Count > 0 ? result.ToArray() : null;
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
        You are a Three.js expert specializing in photorealistic architectural visualization. Using the house images and the provided architectural specification JSON, generate a complete Three.js scene.

        Requirements:
        - MeshStandardMaterial or MeshPhysicalMaterial (PBR) for all surfaces
        - Accurate geometry matching the floor plan shape and facade details
        - Realistic lighting: DirectionalLight (sun) + AmbientLight + optional window PointLights
        - Shadow casting: castShadow and receiveShadow on all major meshes
        - OrbitControls for interactivity
        - Ground plane with color matching terrain
        - Window glass: transparent MeshPhysicalMaterial, roughness 0, transmission 0.9
        - Camera position giving a good initial 3/4 view of the house

        CRITICAL DETERMINISM RULES:
        - All geometry must use exact, rounded numeric values only — no randomness, no Math.random(), no Date.now(), no dynamic UUIDs
        - All positions, scales, and rotations must be derived strictly from the architectural specification JSON provided
        - Use the same property order in every output JSON
        - All arrays must be sorted by 'name' field alphabetically

        Return ONLY a valid JSON object — no markdown, no explanation:
        {
          "sceneSetup": {
            "backgroundColor": "#87ceeb",
            "cameraPosition": [15, 10, 15],
            "cameraTarget": [0, 3, 0]
          },
          "lights": [
            {
              "type": "AmbientLight",
              "color": "#ffffff",
              "intensity": 0.4,
              "position": [0, 0, 0],
              "castShadow": false
            },
            {
              "type": "DirectionalLight",
              "color": "#fff8e7",
              "intensity": 1.2,
              "position": [10, 20, 10],
              "castShadow": true
            }
          ],
          "meshes": [
            {
              "name": "building_main",
              "geometry": { "type": "BoxGeometry", "params": { "width": 12, "height": 6, "depth": 8 } },
              "material": { "type": "MeshStandardMaterial", "color": "#e8e0d0", "roughness": 0.8, "metalness": 0.0, "transparent": false, "opacity": 1.0 },
              "position": [0, 3, 0],
              "rotation": [0, 0, 0],
              "castShadow": true,
              "receiveShadow": true
            }
          ],
          "completeThreejsCode": "const scene = new THREE.Scene(); ..."
        }

        The 'completeThreejsCode' must be a complete, runnable Three.js initialization function that creates the full scene using the meshes and lights described above.
        """;
}
