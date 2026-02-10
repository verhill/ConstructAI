using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Models.FloorPlan;
using Microsoft.Extensions.Configuration;

namespace ConstructAI.Infrastructure.OpenAI.FloorPlan;

public sealed class OpenAIFloorPlanGenerationService : IFloorPlanGenerationService
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _model;

    public OpenAIFloorPlanGenerationService(HttpClient http, IConfiguration config)
    {
        _http = http;

        _apiKey = config["OpenAI:ApiKey"]
            ?? throw new InvalidOperationException("OpenAI:ApiKey saknas.");

        _model = config["OpenAI:FloorPlanModel"] ?? "gpt-4.1-mini";
    }

    public async Task<FloorPlanSpecDto> GenerateFromImageAsync(
        string imageUrl,
        long conceptPublicId,
        int seed,
        string? userPrompt,
        int? floors,
        double? targetAreaM2,
        CancellationToken ct)
    {
        var system = BuildSystemInstruction();

        var effectiveFloors = floors is null or <= 0 ? 2 : floors.Value;
        var user = BuildUserInstruction(conceptPublicId, seed, userPrompt, effectiveFloors, targetAreaM2);

        var payload = new
        {
            model = _model,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new { role = "system", content = system },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = user },
                        new { type = "image_url", image_url = new { url = imageUrl } }
                    }
                }
            },
            temperature = 0.0,
            max_tokens = 8000
        };

        var raw = await CallOpenAIAsync(payload, ct);

        Console.WriteLine("=== FLOORPLAN RAW (first) ===");
        Console.WriteLine(raw);
        Console.WriteLine("=== END RAW ===");

        // ---- First attempt
        FloorPlanSpecDto? spec = null;
        var errors = new List<string>();

        if (TryParseSpec(raw, out spec))
        {
            if (ValidateAndNormalizeSpec(spec!, out errors))
                return spec!;
        }

        // Repair-retry with concrete error list
        var issues = errors.Count > 0 ? string.Join("\n- ", errors) : "(parse failed)";

        var repairPayload = new
        {
            model = _model,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new { role = "system", content = BuildRepairSystemInstruction() },
                new
                {
                    role = "user",
                    content =
                        "Return ONLY corrected JSON matching the schema.\n\n" +
                        "Validation errors:\n- " + issues + "\n\n" +
                        "Original output:\n" + raw
                }
            },
            temperature = 0.0,
            max_tokens = 8000
        };

        var repaired = await CallOpenAIAsync(repairPayload, ct);

        Console.WriteLine("=== FLOORPLAN RAW (repair) ===");
        Console.WriteLine(repaired);
        Console.WriteLine("=== END REPAIR ===");

        // ---- Repair attempt
        FloorPlanSpecDto? spec2 = null;
        var errors2 = new List<string>();

        if (TryParseSpec(repaired, out spec2))
        {
            Console.WriteLine("Parsed OK. Levels=" + spec2!.Levels.Count);
            Console.WriteLine("Level0 rooms=" + spec2!.Levels[0].Rooms.Count);
        }
        else
        {
            Console.WriteLine("Parsed FAILED.");
        }

        if (TryParseSpec(repaired, out spec2))
        {
            if (ValidateAndNormalizeSpec(spec2!, out errors2))
                return spec2!;
        }

        var issues2 = errors2.Count > 0 ? string.Join("\n- ", errors2) : "(parse failed)";
        throw new InvalidOperationException(
            "Kunde inte generera en giltig FloorPlanSpecDto (även efter repair).\n\n" +
            "Sista valideringsfel:\n- " + issues2);
    }

    private async Task<string> CallOpenAIAsync(object payload, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        var body = JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        req.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var res = await _http.SendAsync(req, ct);
        var resBody = await res.Content.ReadAsStringAsync(ct);

        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException($"OpenAI call failed: {(int)res.StatusCode} {res.ReasonPhrase}\n{resBody}");

        using var doc = JsonDocument.Parse(resBody);

        var choices = doc.RootElement.GetProperty("choices");
        if (choices.GetArrayLength() == 0)
            throw new InvalidOperationException("OpenAI svarade utan choices.");

        var message = choices[0].GetProperty("message");
        if (!message.TryGetProperty("content", out var contentEl))
            throw new InvalidOperationException("OpenAI svarade utan message.content.");

        var content = contentEl.GetString();
        return content?.Trim() ?? "";
    }

    private static bool TryParseSpec(string raw, out FloorPlanSpecDto? spec)
    {
        spec = null;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        try
        {
            spec = JsonSerializer.Deserialize<FloorPlanSpecDto>(
                raw.Trim(),
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            return spec is not null
                   && spec.Levels is not null
                   && spec.Levels.Count > 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("JSON parse exception:");
            Console.WriteLine(e.ToString());
            return false;
        }
    }

    private static string StripCodeFences(string s)
    {
        s = s.Trim();
        if (!s.StartsWith("```")) return s;

        var firstNewline = s.IndexOf('\n');
        var lastFence = s.LastIndexOf("```", StringComparison.Ordinal);

        if (firstNewline > 0 && lastFence > firstNewline)
            return s.Substring(firstNewline + 1, lastFence - firstNewline - 1).Trim();

        return s;
    }

    private static string ExtractJsonObject(string s)
    {
        s = s.Trim();

        var start = s.IndexOf('{');
        var end = s.LastIndexOf('}');

        if (start >= 0 && end > start)
            return s.Substring(start, end - start + 1).Trim();

        return s;
    }

    // ---------------------------
    // 🔒 Stronger prompting
    // ---------------------------
    private static string BuildSystemInstruction()
    {
        return
@"You are an architect assistant.
You must analyze the provided EXTERIOR house image and produce a PLAUSIBLE interior floorplan.

CRITICAL OUTPUT RULES:
- Output ONLY valid JSON (no markdown, no commentary).
- The JSON MUST match the FloorPlanSpecDto shape exactly:
{
  ""conceptId"": ""string"",
  ""createdAt"": ""ISO-8601 string"",
  ""seed"": number,
  ""levels"": [
    {
      ""level"": number,
      ""widthM"": number,
      ""depthM"": number,
      ""walls"": [
        { ""id"": ""string"", ""level"": number, ""a"": {""xM"":number,""yM"":number}, ""b"": {""xM"":number,""yM"":number}, ""thicknessM"": number, ""isExterior"": boolean }
      ],
      ""rooms"": [
        { ""id"": ""string"", ""level"": number, ""type"": ""string"", ""label"": ""string"", ""areaM2"": number, ""polygon"": [ {""xM"":number,""yM"":number} ] }
      ],
      ""doors"": [ { ""id"": ""string"", ""level"": number, ""wallId"": ""string"", ""offsetM"": number, ""widthM"": number, ""swing"": ""left|right"" } ],
      ""windows"": [ { ""id"": ""string"", ""level"": number, ""wallId"": ""string"", ""offsetM"": number, ""widthM"": number } ]
    }
  ]
}

GEOMETRY RULES (MUST FOLLOW):
- Coordinates are meters: x in [0..widthM], y in [0..depthM].
- Rooms MUST be axis-aligned rectangles for MVP stability: polygon has exactly 4 points.
- All rooms must be fully inside the footprint. No negative coordinates.
- Rooms MUST NOT overlap each other (touching edges is allowed).

WALL RULES:
- Create 4 exterior walls as a rectangle around the footprint, thicknessM ≈ 0.22, isExterior=true.
- Interior walls thicknessM ≈ 0.12, isExterior=false.
- doors[].wallId and windows[].wallId must reference existing walls in the same level.

FUNCTIONAL LAYOUT RULES (MUST FOLLOW):
- There MUST be an entry door on level 0 (or level 1 if you use 1-based indexing) on an EXTERIOR wall.
- There MUST be a stair zone on each level for multi-floor plans:
  - Represent stairs as a room with type ""stairs"" and label ""Trappa"".
  - The stairs rectangle should be in approximately the same x/y position on each level.
- Avoid 'striped' layouts. Do not split the whole width into equal vertical slices.
  - Use varied room sizes and at least one central circulation/hall/landing area.
- Typical Swedish/Scandinavian plan guidance:
  - Ground: Entrance hall (hall) + stairs + open living/kitchen (living+kitchen or living and kitchen) + bathroom/WC + optionally storage/laundry.
  - Upper: 2-4 bedrooms + bathroom + landing (hall) + stairs.
- Windows: place larger windows on living/kitchen side. Keep windows plausible (not 20 windows, 1-4 per level is enough).

IMPORTANT: room.areaM2 MUST equal the rectangle area: (maxX-minX)*(maxY-minY).
If details are ambiguous, make reasonable assumptions but keep the plan coherent, buildable, and realistic.
If the image cannot be accessed or is unclear, DO NOT refuse.
Still output valid JSON by making reasonable assumptions based on common Swedish houses and the user preferences.
";
    }

    private static string BuildRepairSystemInstruction()
    {
        return
@"You repair and correct invalid floor plan JSON.
Return ONLY valid JSON that matches the schema exactly. No markdown, no explanations.

HARD REQUIREMENTS (NON-NEGOTIABLE):
- EVERY room.polygon MUST contain EXACTLY 4 points (axis-aligned rectangle).
- NEVER output polygons with 5+ points.
- If the original room is non-rectangular, replace it with the best-fitting rectangle.
- Ensure all coordinates are within bounds: 0..widthM and 0..depthM.
- Rooms MUST NOT overlap (touching edges is allowed).
- doors[].wallId and windows[].wallId must reference an existing wall in the same level.
- The first level MUST have an exterior entry door (door on a wall where isExterior=true).
- Each level MUST include a hall (type=hall) and stairs (type=stairs).

AREA RULE:
- Set areaM2 equal to rectangle area: (maxX-minX)*(maxY-minY).";
    }

    private static string BuildUserInstruction(
        long conceptPublicId,
        int seed,
        string? userPrompt,
        int floors,
        double? targetAreaM2)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"conceptId: \"{conceptPublicId}\"");
        sb.AppendLine($"seed: {seed}");
        sb.AppendLine($"Floors: {floors}");

        if (targetAreaM2 is not null && targetAreaM2 > 10)
        {
            var footprint = targetAreaM2.Value / Math.Max(1, floors);
            sb.AppendLine($"Target total area: {targetAreaM2:0.##} m2 (approx).");
            sb.AppendLine($"Target footprint per floor: {footprint:0.##} m2 (approx).");
            sb.AppendLine("Choose widthM and depthM such that widthM*depthM is close to target footprint, with an aspect ratio between 1.2 and 1.8.");
        }
        else
        {
            sb.AppendLine("Choose a plausible footprint size based on the image (common is around 60-90 m2 per floor for a 2-story single-family house).");
        }

        sb.AppendLine();
        sb.AppendLine("User preferences:");
        sb.AppendLine(string.IsNullOrWhiteSpace(userPrompt) ? "(none)" : userPrompt.Trim());

        sb.AppendLine();
        sb.AppendLine(
@"IMPORTANT: Use the image as the primary source for:
- footprint shape (rectangular vs L-shape), approximate aspect ratio
- which facade likely contains the main entrance
- which side likely has the largest glazing (place living/kitchen there)

Use the user preferences ONLY to decide:
- number of bedrooms and bathrooms per level
- whether the kitchen is open/closed
- whether to include laundry/storage/office");

        sb.AppendLine();
        sb.AppendLine("Non-negotiable layout requirements:");
        sb.AppendLine("- Ground level MUST include: Hall (type=hall), Stairs (type=stairs), Open living/kitchen (type=living and/or kitchen), and a WC/bathroom (type=bathroom).");
        sb.AppendLine("- Upper levels MUST include: Bedrooms (type=bedroom), Bathroom (type=bathroom), Landing/Hall (type=hall), and Stairs (type=stairs).");
        sb.AppendLine("- Do not make 3 equal vertical stripes for bedrooms. Use varied room sizes and a landing corridor.");
        sb.AppendLine("- Ensure all rooms are reachable from hall/landing (conceptually).");

        sb.AppendLine();
        sb.AppendLine(
@"Room count guidance:
- If 2 floors and total area ~140m2: aim for 7–10 rooms total including hall/stairs/storage (not counting walls).
- Ground: hall + stairs + living + kitchen + bathroom + (laundry or storage).
- Upper: landing/hall + stairs + 3 bedrooms + bathroom (+ optional walk-in closet).");

        sb.AppendLine();
        sb.AppendLine("Now generate the floorplan JSON. Output ONLY JSON.");
        return sb.ToString();
    }

    // ---------------------------
    // ✅ Validation / Quality gate + normalization
    // ---------------------------
    private static bool ValidateAndNormalizeSpec(FloorPlanSpecDto spec, out List<string> errors)
    {
        errors = new List<string>();

        if (spec.Levels is null || spec.Levels.Count == 0)
        {
            errors.Add("No levels.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(spec.ConceptId)) errors.Add("conceptId missing/empty.");
        if (string.IsNullOrWhiteSpace(spec.CreatedAt)) errors.Add("createdAt missing/empty.");

        foreach (var lvl in spec.Levels)
        {
            if (lvl.WidthM <= 0 || lvl.DepthM <= 0)
                errors.Add($"Level {lvl.Level}: invalid widthM/depthM.");

            if (lvl.Walls is null || lvl.Walls.Count < 4)
                errors.Add($"Level {lvl.Level}: expected at least 4 walls.");

            if (lvl.Rooms is null || lvl.Rooms.Count == 0)
                errors.Add($"Level {lvl.Level}: no rooms.");

            // Require hall + stairs
            if (lvl.Rooms is not null)
            {
                var hasHall = lvl.Rooms.Any(r => string.Equals(r.Type, "hall", StringComparison.OrdinalIgnoreCase));
                var hasStairs = lvl.Rooms.Any(r => string.Equals(r.Type, "stairs", StringComparison.OrdinalIgnoreCase));
                if (!hasHall) errors.Add($"Level {lvl.Level}: missing hall room (type=hall).");
                if (!hasStairs) errors.Add($"Level {lvl.Level}: missing stairs room (type=stairs).");
            }

            // Door/window wall references
            if (lvl.Doors is not null && lvl.Walls is not null)
            {
                foreach (var d in lvl.Doors)
                {
                    if (!lvl.Walls.Any(w => w.Id == d.WallId))
                        errors.Add($"Level {lvl.Level}: door {d.Id} references missing wallId {d.WallId}.");
                }
            }

            if (lvl.Windows is not null && lvl.Walls is not null)
            {
                foreach (var w in lvl.Windows)
                {
                    if (!lvl.Walls.Any(x => x.Id == w.WallId))
                        errors.Add($"Level {lvl.Level}: window {w.Id} references missing wallId {w.WallId}.");
                }
            }

            // Rooms: must be rectangles, within bounds, non-overlapping
            if (lvl.Rooms is not null)
            {
                var rects = new List<(string id, double minX, double minY, double maxX, double maxY)>();

                foreach (var r in lvl.Rooms)
                {
                    if (r.Polygon is null || r.Polygon.Count != 4)
                    {
                        errors.Add($"Level {lvl.Level}: room {r.Id} must be rectangle polygon with 4 points.");
                        continue;
                    }

                    var xs = r.Polygon.Select(p => p.XM).ToArray();
                    var ys = r.Polygon.Select(p => p.YM).ToArray();

                    var minX = xs.Min();
                    var maxX = xs.Max();
                    var minY = ys.Min();
                    var maxY = ys.Max();

                    if (minX < 0 || minY < 0 || maxX > lvl.WidthM || maxY > lvl.DepthM)
                        errors.Add($"Level {lvl.Level}: room {r.Id} out of bounds.");

                    var rectArea = Math.Abs((maxX - minX) * (maxY - minY));
                    if (rectArea <= 0.5)
                        errors.Add($"Level {lvl.Level}: room {r.Id} area too small ({rectArea:0.##}m2).");

                    // Normalize: areaM2 = rectangle area (så du slipper fail på AI:s area)
                    r.AreaM2 = rectArea;

                    rects.Add((r.Id, minX, minY, maxX, maxY));
                }

                // Overlap check (AABB). Allow touching edges.
                for (int i = 0; i < rects.Count; i++)
                {
                    for (int j = i + 1; j < rects.Count; j++)
                    {
                        if (Overlaps(rects[i], rects[j]))
                            errors.Add($"Level {lvl.Level}: rooms overlap: {rects[i].id} and {rects[j].id}.");
                    }
                }
            }
        }

        // Entry door check on first level (lowest)
        var first = spec.Levels.OrderBy(l => l.Level).FirstOrDefault();
        if (first is not null)
        {
            var hasExteriorDoor =
                first.Doors is not null &&
                first.Walls is not null &&
                first.Doors.Any(d => first.Walls.Any(w => w.Id == d.WallId && w.IsExterior));

            if (!hasExteriorDoor)
                errors.Add("First level: missing exterior entry door (door on exterior wall).");
        }

        return errors.Count == 0;
    }

    private static bool Overlaps(
        (string id, double minX, double minY, double maxX, double maxY) a,
        (string id, double minX, double minY, double maxX, double maxY) b)
    {
        // Strict overlap (touching edges is OK)
        var xOverlap = a.minX < b.maxX && a.maxX > b.minX;
        var yOverlap = a.minY < b.maxY && a.maxY > b.minY;
        return xOverlap && yOverlap;
    }
}
