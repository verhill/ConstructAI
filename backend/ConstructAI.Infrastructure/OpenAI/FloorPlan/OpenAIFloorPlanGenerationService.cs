using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Models.FloorPlan;
using Microsoft.Extensions.Configuration;

namespace ConstructAI.Infrastructure.OpenAI.FloorPlan;

// Ersatt av ClaudeFloorPlanService – behålls som referens men registreras inte längre i DI
public sealed class OpenAIFloorPlanGenerationService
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

        var         payload = new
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
            {
                NormalizeOrientationByEntryDoor(spec!);
                return spec!;
            }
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

        if (TryParseSpec(repaired, out spec2) && ValidateAndNormalizeSpec(spec2!, out errors2))
        {
            NormalizeOrientationByEntryDoor(spec2!);
            Console.WriteLine("Parsed OK. Levels=" + spec2!.Levels.Count);
            Console.WriteLine("Level0 rooms=" + spec2!.Levels[0].Rooms.Count);
            return spec2!;
        }

        // Last-resort autocorrect if AI output is close but fails strict geometry checks.
        var candidate = spec2 ?? spec;
        if (candidate is not null)
        {
            var clone = DeepClone(candidate);
            if (clone is not null
                && TryAutoFixSpec(clone)
                && ValidateAndNormalizeSpec(clone, out var errors3))
            {
                NormalizeOrientationByEntryDoor(clone);
                Console.WriteLine("Parsed OK after auto-fix. Levels=" + clone.Levels.Count);
                Console.WriteLine("Level0 rooms=" + clone.Levels[0].Rooms.Count);
                return clone;
            }

            if (clone is not null)
            {
                Console.WriteLine("Auto-fix failed.");
            }
        }
        else
        {
            Console.WriteLine("Parsed FAILED.");
        }

        var allErrors = errors2.Count > 0 ? string.Join("; ", errors2) : "parse failed";
        throw new InvalidOperationException($"Kunde inte generera en giltig FloorPlanSpecDto (även efter repair): {allErrors}");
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

    private static FloorPlanSpecDto? DeepClone(FloorPlanSpecDto spec)
    {
        try
        {
            var json = JsonSerializer.Serialize(spec);
            return JsonSerializer.Deserialize<FloorPlanSpecDto>(
                json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
        }
        catch
        {
            return null;
        }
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
- Footprint MUST follow the house silhouette from the image (can be L/U/T-shaped). Do NOT force a perfect rectangle if the image shows an offset wing. Use multiple exterior wall segments to outline the actual shape.
- widthM/depthM should bound the entire footprint (overall bounding box), but exterior walls must trace the real outline (including courtyards/offsets) and leave voids empty.
- Proportions MUST match the image: preserve the relative wing lengths/depths and notch position. Do not center the notch by default; keep it where the image indicates.
- Keep the footprint anisotropy from the image (overall width vs depth ratio). Do not force a near-square plan if the house massing is clearly elongated.
- Rooms MUST be axis-aligned rectangles for MVP stability: polygon has exactly 4 points.
- All rooms must be fully inside the footprint outline. No negative coordinates. Do not place rooms in areas outside the L-shape.
- Rooms MUST NOT overlap each other (touching edges is allowed).

WALL RULES:
- Exterior walls: thicknessM ≈ 0.22, isExterior=true. Use as many segments as needed (4+), aligned to the footprint from the image (allow L-shape/courtyard). Exterior walls MUST be orthogonal/axis-aligned (no diagonal/chamfered cuts) and should trace the silhouette with 90°/180° corners only.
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
- Exterior walls must follow the footprint silhouette from the image (L/U/T shapes allowed). Do not force a simple rectangle; keep courtyards/offsets empty of rooms. Exterior walls MUST be axis-aligned (no diagonals/chamfers) and form 90°/180° corners only.
- Preserve exterior proportions from the image when repairing: keep relative wing lengths/depths and notch location. Do not ""recenter"" the cutout.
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
            sb.AppendLine("Choose widthM and depthM such that widthM*depthM is close to target footprint, but preserve the image-derived massing ratio (do not force a generic aspect range).");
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

If the image shows an offset wing or courtyard (L/U/T-shape), outline the exterior walls to match that shape and leave the void empty (no rooms/walls across it).
Use only axis-aligned exterior wall segments (no diagonal cuts/chamfers); corners should be 90°/180°.
Preserve relative proportions from the image: wing lengths/depths and notch position must visually match the exterior massing.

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
            List<Pt>? exteriorFootprint = null;

            if (lvl.WidthM <= 0 || lvl.DepthM <= 0)
                errors.Add($"Level {lvl.Level}: invalid widthM/depthM.");

            if (lvl.Walls is null || lvl.Walls.Count < 4)
                errors.Add($"Level {lvl.Level}: expected at least 4 walls.");
            else
            {
                foreach (var w in lvl.Walls)
                {
                    if (w.A is null || w.B is null)
                    {
                        errors.Add($"Level {lvl.Level}: wall {w.Id} has missing endpoints.");
                        continue;
                    }

                    if (!IsWithinBounds(w.A, lvl.WidthM, lvl.DepthM) || !IsWithinBounds(w.B, lvl.WidthM, lvl.DepthM))
                        errors.Add($"Level {lvl.Level}: wall {w.Id} out of bounds.");

                    if (w.IsExterior && !IsAxisAligned(w.A, w.B))
                        errors.Add($"Level {lvl.Level}: exterior wall {w.Id} is diagonal. Only axis-aligned walls are allowed.");
                }

                var exteriorWalls = lvl.Walls.Where(w => w.IsExterior).ToList();
                if (exteriorWalls.Count < 4)
                {
                    errors.Add($"Level {lvl.Level}: expected at least 4 exterior walls.");
                }
                else if (!TryBuildExteriorPolygon(exteriorWalls, out exteriorFootprint, out var footprintError))
                {
                    exteriorFootprint = null;
                    errors.Add($"Level {lvl.Level}: invalid exterior footprint: {footprintError}");
                }
            }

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

                    if (exteriorFootprint is not null && !IsRoomInsideFootprint(minX, minY, maxX, maxY, exteriorFootprint))
                        errors.Add($"Level {lvl.Level}: room {r.Id} is outside exterior footprint.");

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

    private readonly record struct Pt(double X, double Y);

    private static bool IsWithinBounds(Vec2Dto p, double widthM, double depthM)
        => p.XM >= -1e-6 && p.YM >= -1e-6 && p.XM <= widthM + 1e-6 && p.YM <= depthM + 1e-6;

    private static bool IsAxisAligned(Vec2Dto a, Vec2Dto b)
        => Math.Abs(a.XM - b.XM) <= 1e-3 || Math.Abs(a.YM - b.YM) <= 1e-3;

    private static bool TryBuildExteriorPolygon(
        List<WallSegmentDto> exteriorWalls,
        out List<Pt> polygon,
        out string error)
    {
        polygon = new List<Pt>();
        error = string.Empty;

        var pointsByKey = new Dictionary<string, Pt>(StringComparer.Ordinal);
        var adjacency = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var edgeSet = new HashSet<string>(StringComparer.Ordinal);

        static string Key(double x, double y) => $"{Math.Round(x, 3):0.###}|{Math.Round(y, 3):0.###}";
        static string EdgeKey(string a, string b)
            => string.CompareOrdinal(a, b) <= 0 ? $"{a}>{b}" : $"{b}>{a}";

        foreach (var w in exteriorWalls)
        {
            var ka = Key(w.A.XM, w.A.YM);
            var kb = Key(w.B.XM, w.B.YM);

            if (ka == kb)
                continue;

            if (!pointsByKey.ContainsKey(ka))
                pointsByKey[ka] = new Pt(Math.Round(w.A.XM, 3), Math.Round(w.A.YM, 3));
            if (!pointsByKey.ContainsKey(kb))
                pointsByKey[kb] = new Pt(Math.Round(w.B.XM, 3), Math.Round(w.B.YM, 3));

            var ek = EdgeKey(ka, kb);
            if (!edgeSet.Add(ek))
                continue;

            AddUndirectedEdge(adjacency, ka, kb);
        }

        if (adjacency.Count < 4)
        {
            error = "too few footprint vertices.";
            return false;
        }

        // Remove hanging branch stubs (common in AI output where a T-junction appears).
        PruneLeafVertices(adjacency);

        if (adjacency.Count < 4)
        {
            error = "exterior walls collapsed after pruning branches.";
            return false;
        }

        if (!TryFindLargestCycle(adjacency, pointsByKey, out var cycleKeys))
        {
            error = "could not find a closed exterior loop.";
            return false;
        }

        polygon = cycleKeys.Select(k => pointsByKey[k]).ToList();
        polygon = SimplifyCollinearPolygon(polygon);

        if (polygon.Count < 4)
        {
            error = "footprint polygon has fewer than 4 corners.";
            return false;
        }

        var area2 = SignedArea2(polygon);
        if (Math.Abs(area2) <= 1e-6)
        {
            error = "footprint polygon area is zero.";
            return false;
        }

        return true;
    }

    private static void AddUndirectedEdge(
        Dictionary<string, HashSet<string>> adjacency,
        string a,
        string b)
    {
        if (!adjacency.TryGetValue(a, out var na))
        {
            na = new HashSet<string>(StringComparer.Ordinal);
            adjacency[a] = na;
        }

        if (!adjacency.TryGetValue(b, out var nb))
        {
            nb = new HashSet<string>(StringComparer.Ordinal);
            adjacency[b] = nb;
        }

        na.Add(b);
        nb.Add(a);
    }

    private static void PruneLeafVertices(Dictionary<string, HashSet<string>> adjacency)
    {
        var q = new Queue<string>(adjacency.Where(kv => kv.Value.Count <= 1).Select(kv => kv.Key));

        while (q.Count > 0)
        {
            var v = q.Dequeue();
            if (!adjacency.TryGetValue(v, out var ns))
                continue;

            if (ns.Count > 1)
                continue;

            foreach (var n in ns.ToList())
            {
                if (!adjacency.TryGetValue(n, out var nn))
                    continue;

                nn.Remove(v);
                if (nn.Count <= 1)
                    q.Enqueue(n);
            }

            adjacency.Remove(v);
        }
    }

    private static bool TryFindLargestCycle(
        Dictionary<string, HashSet<string>> adjacency,
        Dictionary<string, Pt> pointsByKey,
        out List<string> cycleKeys)
    {
        cycleKeys = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var bestArea = 0.0;
        List<string>? best = null;

        var maxDepth = Math.Min(64, adjacency.Count + 2);

        foreach (var start in adjacency.Keys.OrderBy(x => x, StringComparer.Ordinal))
        {
            var path = new List<string> { start };
            var visited = new HashSet<string>(StringComparer.Ordinal) { start };
            Dfs(start, start, null, path, visited);
        }

        if (best is null)
            return false;

        cycleKeys = best;
        return true;

        void Dfs(
            string start,
            string current,
            string? prev,
            List<string> path,
            HashSet<string> visited)
        {
            if (path.Count > maxDepth)
                return;

            if (!adjacency.TryGetValue(current, out var neighbors))
                return;

            foreach (var next in neighbors)
            {
                if (next == prev)
                    continue;

                if (next == start)
                {
                    if (path.Count >= 4)
                    {
                        var cycle = new List<string>(path);
                        var canonical = CanonicalCycleKey(cycle);
                        if (!seen.Add(canonical))
                            continue;

                        var pts = cycle.Select(k => pointsByKey[k]).ToList();
                        var area = Math.Abs(SignedArea2(pts));
                        if (area > bestArea + 1e-6)
                        {
                            bestArea = area;
                            best = cycle;
                        }
                    }

                    continue;
                }

                if (visited.Contains(next))
                    continue;

                visited.Add(next);
                path.Add(next);
                Dfs(start, next, current, path, visited);
                path.RemoveAt(path.Count - 1);
                visited.Remove(next);
            }
        }
    }

    private static string CanonicalCycleKey(List<string> cycle)
    {
        if (cycle.Count == 0)
            return string.Empty;

        var forward = MinRotationKey(cycle);
        var reversed = new List<string>(cycle);
        reversed.Reverse();
        var backward = MinRotationKey(reversed);

        return string.CompareOrdinal(forward, backward) <= 0 ? forward : backward;
    }

    private static string MinRotationKey(List<string> seq)
    {
        string? best = null;

        for (var i = 0; i < seq.Count; i++)
        {
            var rotated = seq.Skip(i).Concat(seq.Take(i));
            var key = string.Join(">", rotated);
            if (best is null || string.CompareOrdinal(key, best) < 0)
                best = key;
        }

        return best ?? string.Empty;
    }

    private static List<Pt> SimplifyCollinearPolygon(List<Pt> polygon)
    {
        if (polygon.Count < 4)
            return polygon;

        var result = new List<Pt>();
        for (var i = 0; i < polygon.Count; i++)
        {
            var prev = polygon[(i - 1 + polygon.Count) % polygon.Count];
            var cur = polygon[i];
            var next = polygon[(i + 1) % polygon.Count];

            if (IsCollinear(prev, cur, next) && IsPointBetween(prev, cur, next))
                continue;

            result.Add(cur);
        }

        return result.Count >= 4 ? result : polygon;
    }

    private static bool IsCollinear(Pt a, Pt b, Pt c)
    {
        var cross = (b.Y - a.Y) * (c.X - b.X) - (b.X - a.X) * (c.Y - b.Y);
        return Math.Abs(cross) <= 1e-6;
    }

    private static bool IsPointBetween(Pt a, Pt b, Pt c)
    {
        if (Math.Abs(a.X - c.X) <= 1e-6)
        {
            if (Math.Abs(b.X - a.X) > 1e-6) return false;
            var minY = Math.Min(a.Y, c.Y) - 1e-6;
            var maxY = Math.Max(a.Y, c.Y) + 1e-6;
            return b.Y >= minY && b.Y <= maxY;
        }

        if (Math.Abs(a.Y - c.Y) <= 1e-6)
        {
            if (Math.Abs(b.Y - a.Y) > 1e-6) return false;
            var minX = Math.Min(a.X, c.X) - 1e-6;
            var maxX = Math.Max(a.X, c.X) + 1e-6;
            return b.X >= minX && b.X <= maxX;
        }

        return false;
    }

    private static double SignedArea2(List<Pt> polygon)
    {
        var area2 = 0.0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            area2 += (a.X * b.Y) - (b.X * a.Y);
        }

        return area2;
    }

    private static bool IsRoomInsideFootprint(double minX, double minY, double maxX, double maxY, List<Pt> footprint)
    {
        var points = new[]
        {
            new Pt(minX, minY),
            new Pt(maxX, minY),
            new Pt(maxX, maxY),
            new Pt(minX, maxY),
            new Pt((minX + maxX) / 2.0, (minY + maxY) / 2.0)
        };

        return points.All(p => IsPointInOrOnPolygon(p, footprint));
    }

    private static bool IsPointInOrOnPolygon(Pt p, List<Pt> polygon)
    {
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            if (IsPointOnSegment(p, a, b))
                return true;
        }

        var inside = false;
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];

            var intersects = ((a.Y > p.Y) != (b.Y > p.Y)) &&
                             (p.X < (b.X - a.X) * (p.Y - a.Y) / ((b.Y - a.Y) + 1e-12) + a.X);

            if (intersects)
                inside = !inside;
        }

        return inside;
    }

    private static bool IsPointOnSegment(Pt p, Pt a, Pt b)
    {
        var cross = (p.Y - a.Y) * (b.X - a.X) - (p.X - a.X) * (b.Y - a.Y);
        if (Math.Abs(cross) > 1e-6) return false;

        var dot = (p.X - a.X) * (b.X - a.X) + (p.Y - a.Y) * (b.Y - a.Y);
        if (dot < -1e-6) return false;

        var lenSq = (b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y);
        return dot <= lenSq + 1e-6;
    }

    private static bool TryAutoFixSpec(FloorPlanSpecDto spec)
    {
        if (spec.Levels is null || spec.Levels.Count == 0) return false;

        foreach (var lvl in spec.Levels)
        {
            if (lvl.Rooms is null || lvl.Rooms.Count == 0 || lvl.Walls is null || lvl.Walls.Count == 0)
                continue;

            var exteriorWalls = lvl.Walls.Where(w => w.IsExterior).ToList();
            if (exteriorWalls.Count < 4) continue;
            if (!TryBuildExteriorPolygon(exteriorWalls, out var footprint, out _)) continue;

            var candidates = new List<(RoomPolygonDto room, double minX, double minY, double maxX, double maxY, double area, int rank)>();
            foreach (var r in lvl.Rooms)
            {
                if (r.Polygon is null || r.Polygon.Count < 4) continue;

                var xs = r.Polygon.Select(p => p.XM).ToArray();
                var ys = r.Polygon.Select(p => p.YM).ToArray();
                var minX = Clamp(xs.Min(), 0, lvl.WidthM);
                var maxX = Clamp(xs.Max(), 0, lvl.WidthM);
                var minY = Clamp(ys.Min(), 0, lvl.DepthM);
                var maxY = Clamp(ys.Max(), 0, lvl.DepthM);
                var area = Math.Abs((maxX - minX) * (maxY - minY));

                var rank = RoomPriority(r.Type);
                candidates.Add((r, minX, minY, maxX, maxY, area, rank));
            }

            var kept = new List<(string id, double minX, double minY, double maxX, double maxY, RoomPolygonDto room)>();
            foreach (var c in candidates
                         .OrderByDescending(x => x.rank)
                         .ThenByDescending(x => x.area))
            {
                if (c.area <= 0.5) continue;
                if (!IsRoomInsideFootprint(c.minX, c.minY, c.maxX, c.maxY, footprint)) continue;

                var rect = (id: c.room.Id, minX: c.minX, minY: c.minY, maxX: c.maxX, maxY: c.maxY);
                var overlaps = kept.Any(k => Overlaps(rect, (k.id, k.minX, k.minY, k.maxX, k.maxY)));
                if (overlaps) continue;

                c.room.Polygon = new List<Vec2Dto>
                {
                    new() { XM = Math.Round(c.minX, 3), YM = Math.Round(c.minY, 3) },
                    new() { XM = Math.Round(c.maxX, 3), YM = Math.Round(c.minY, 3) },
                    new() { XM = Math.Round(c.maxX, 3), YM = Math.Round(c.maxY, 3) },
                    new() { XM = Math.Round(c.minX, 3), YM = Math.Round(c.maxY, 3) }
                };
                c.room.AreaM2 = Math.Round(c.area, 3);
                kept.Add((c.room.Id, c.minX, c.minY, c.maxX, c.maxY, c.room));
            }

            lvl.Rooms = kept.Select(k => k.room).ToList();
        }

        return true;
    }

    private static int RoomPriority(string? type)
    {
        if (string.Equals(type, "hall", StringComparison.OrdinalIgnoreCase)) return 100;
        if (string.Equals(type, "stairs", StringComparison.OrdinalIgnoreCase)) return 95;
        if (string.Equals(type, "bathroom", StringComparison.OrdinalIgnoreCase)) return 80;
        if (string.Equals(type, "bedroom", StringComparison.OrdinalIgnoreCase)) return 70;
        if (string.Equals(type, "living", StringComparison.OrdinalIgnoreCase)) return 65;
        if (string.Equals(type, "kitchen", StringComparison.OrdinalIgnoreCase)) return 60;
        return 50;
    }

    private static double Clamp(double value, double min, double max)
        => Math.Min(max, Math.Max(min, value));

    private static void NormalizeOrientationByEntryDoor(FloorPlanSpecDto spec)
    {
        if (spec.Levels is null || spec.Levels.Count == 0) return;

        var first = spec.Levels.OrderBy(l => l.Level).First();
        if (first.Walls is null || first.Doors is null || first.Walls.Count == 0 || first.Doors.Count == 0) return;

        var entryDoor = first.Doors.FirstOrDefault(d => first.Walls.Any(w => w.Id == d.WallId && w.IsExterior));
        if (entryDoor is null) return;

        var entryWall = first.Walls.FirstOrDefault(w => w.Id == entryDoor.WallId && w.IsExterior);
        if (entryWall is null) return;

        // Keep left/right as generated by AI; only flip vertically if entry ends up on the "back" side.
        var entryMidY = (entryWall.A.YM + entryWall.B.YM) / 2.0;
        var shouldFlipY = entryMidY < (first.DepthM / 2.0);
        if (!shouldFlipY) return;

        foreach (var lvl in spec.Levels)
            FlipLevelY(lvl);
    }

    private static void FlipLevelY(FloorPlanLevelDto lvl)
    {
        var depth = lvl.DepthM;
        if (depth <= 0) return;

        if (lvl.Walls is not null)
        {
            foreach (var w in lvl.Walls)
            {
                if (w.A is not null) w.A.YM = Math.Round(depth - w.A.YM, 3);
                if (w.B is not null) w.B.YM = Math.Round(depth - w.B.YM, 3);
            }
        }

        if (lvl.Rooms is not null)
        {
            foreach (var r in lvl.Rooms)
            {
                if (r.Polygon is null) continue;
                foreach (var p in r.Polygon)
                    p.YM = Math.Round(depth - p.YM, 3);
            }
        }
    }
}
