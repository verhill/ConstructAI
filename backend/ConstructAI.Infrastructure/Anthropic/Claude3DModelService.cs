using System.Text;
using System.Text.Json;
using ConstructAI.Application.Interfaces;
using ConstructAI.Application.Models.Model3D;
using Microsoft.Extensions.Configuration;

namespace ConstructAI.Infrastructure.Anthropic;

public sealed class Claude3DModelService : I3DModelGenerationService
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _model;

    public Claude3DModelService(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["Claude3D:ApiKey"]
            ?? throw new InvalidOperationException("Claude3D:ApiKey saknas i konfigurationen.");
        _model = config["Claude3D:3DModel"] ?? "claude-sonnet-4-6";
    }

    public async Task<HouseGeometry3DResult> GenerateHouseGeometryAsync(
        string conceptImageUrl,
        string shapeKey,
        int floors,
        string? shapeImageUrl,
        CancellationToken ct)
    {
        // ── Steg 1: Generera en detaljerad arkitektonisk analys av bilderna ──────
        Console.WriteLine("=== STEG 1: Genererar arkitektonisk prompt från bilder ===");
        var architectureDescription = await GenerateArchitectureDescriptionAsync(
            conceptImageUrl, shapeImageUrl, shapeKey, floors, ct);

        Console.WriteLine("=== STEG 1 RESULTAT ===");
        Console.WriteLine(architectureDescription.Length > 2000
            ? architectureDescription[..2000] + "…(truncated)"
            : architectureDescription);
        Console.WriteLine("=== SLUT STEG 1 ===");

        // ── Steg 2: Generera JSON-geometri med bilderna + analysen ───────────────
        var systemPrompt = BuildSystemPrompt();
        var userText = BuildUserText(shapeKey, floors, architectureDescription);

        var raw = await CallClaudeAsync(systemPrompt, userText, conceptImageUrl, shapeImageUrl, ct);

        Console.WriteLine("=== STEG 2 (3D RAW) ===");
        Console.WriteLine(raw.Length > 3000 ? raw[..3000] + "…(truncated)" : raw);
        Console.WriteLine("=== SLUT STEG 2 ===");

        if (TryParseResult(raw, shapeKey, floors, out var result))
            return result!;

        // Reparationsförsök
        var repaired = await CallClaudeRepairAsync(systemPrompt, userText, conceptImageUrl, shapeImageUrl, raw, ct);

        Console.WriteLine("=== STEG 2 (REPAIR) ===");
        Console.WriteLine(repaired.Length > 3000 ? repaired[..3000] + "…(truncated)" : repaired);
        Console.WriteLine("=== SLUT REPAIR ===");

        if (TryParseResult(repaired, shapeKey, floors, out var result2))
            return result2!;

        throw new InvalidOperationException(
            "Kunde inte generera giltig 3D-geometri från Claude (även efter repair).");
    }

    // ─── Steg 1: Arkitektonisk analys ──────────────────────────────────────────

    private async Task<string> GenerateArchitectureDescriptionAsync(
        string conceptImageUrl,
        string? shapeImageUrl,
        string shapeKey,
        int floors,
        CancellationToken ct)
    {
        var contentParts = new List<object>();

        contentParts.Add(new { type = "text", text = "Konceptbild (exteriör) – husets utseende utifrån:" });
        contentParts.Add(new { type = "image", source = new { type = "url", url = conceptImageUrl } });

        if (!string.IsNullOrWhiteSpace(shapeImageUrl))
        {
            contentParts.Add(new { type = "text", text = "Husplatta/fotavtryck – referensbild för husformens grundplan:" });
            contentParts.Add(new { type = "image", source = new { type = "url", url = shapeImageUrl } });
        }

        contentParts.Add(new
        {
            type = "text",
            text = $"""
            Analysera båda bilderna ovan och beskriv husets arkitektur i detalj.
            Husform (footprint): {shapeKey}, antal våningar: {floors}.

            Beskriv specifikt:
            1. Husvolymer och proportioner: uppskattad bredd × djup i meter, primär volym och eventuella tillbyggnader/vingar
            2. Taktyp (sadeltak/platt tak/valmtak/pulpettak), ungefärlig takvinkel i grader, nockriktning, takutsprång
            3. Fasadfärger (dominanta hex-värden): fasad, tak, fönster, trim, sockel
            4. Fönsterplaceringar: antal fönster per fasad, relativa positioner (xRel 0..1), vilken våning (yFloor), storlek
            5. Sekundära volymer: finns det lägre tillbyggda delar, vingar eller entrépartier? Beskriv deras position relativt primärvolymen.

            Ge en konkret, teknisk beskrivning som ska användas för att bygga en korrekt 3D-modell.
            """
        });

        var systemMsg = """
            Du är en expert husarkitekt och 3D-analytiker. Analysera husbilder och producera en
            exakt, teknisk arkitektonisk beskrivning på svenska. Fokusera på mätbara detaljer:
            dimensioner, färger (hex), vinklar, relativa positioner. Inga generella kommentarer –
            enbart konkreta observationer från bilderna.
            """;

        var payload = new
        {
            model = _model,
            max_tokens = 2048,
            system = systemMsg,
            messages = new[] { new { role = "user", content = contentParts } }
        };

        return await PostToAnthropicAsync(payload, ct);
    }

    // ─── Steg 2: Geometry API calls ─────────────────────────────────────────────

    private async Task<string> CallClaudeAsync(
        string systemPrompt,
        string userText,
        string conceptImageUrl,
        string? shapeImageUrl,
        CancellationToken ct)
    {
        var contentParts = BuildImageContentParts(conceptImageUrl, shapeImageUrl, userText);

        var payload = new
        {
            model = _model,
            max_tokens = 4096,
            system = systemPrompt,
            messages = new[] { new { role = "user", content = contentParts } }
        };

        return await PostToAnthropicAsync(payload, ct);
    }

    private async Task<string> CallClaudeRepairAsync(
        string systemPrompt,
        string userText,
        string conceptImageUrl,
        string? shapeImageUrl,
        string failedOutput,
        CancellationToken ct)
    {
        var originalContent = BuildImageContentParts(conceptImageUrl, shapeImageUrl, userText);
        var truncated = failedOutput.Length > 2000 ? failedOutput[..2000] : failedOutput;

        var payload = new
        {
            model = _model,
            max_tokens = 4096,
            system = systemPrompt,
            messages = new object[]
            {
                new { role = "user", content = originalContent },
                new { role = "assistant", content = truncated },
                new
                {
                    role = "user",
                    content = new[]
                    {
                        new { type = "text", text = "Det föregående svaret var ogiltigt JSON. Returnera ENBART komplett giltig JSON utan markdown, inga kommentarer, inga förklaringar." }
                    }
                }
            }
        };

        return await PostToAnthropicAsync(payload, ct);
    }

    private static List<object> BuildImageContentParts(
        string conceptImageUrl,
        string? shapeImageUrl,
        string userText)
    {
        var parts = new List<object>
        {
            new { type = "text", text = "Konceptbild (exteriör):" },
            new { type = "image", source = new { type = "url", url = conceptImageUrl } }
        };

        if (!string.IsNullOrWhiteSpace(shapeImageUrl))
        {
            parts.Add(new { type = "text", text = "Husplatta/fotavtryck:" });
            parts.Add(new { type = "image", source = new { type = "url", url = shapeImageUrl } });
        }

        parts.Add(new { type = "text", text = userText });
        return parts;
    }

    private async Task<string> PostToAnthropicAsync(object payload, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
        req.Headers.Add("x-api-key", _apiKey);
        req.Headers.Add("anthropic-version", "2023-06-01");

        var body = JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        req.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var res = await _http.SendAsync(req, ct);
        var resBody = await res.Content.ReadAsStringAsync(ct);

        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException(
                $"Anthropic API misslyckades: {(int)res.StatusCode} {res.ReasonPhrase}\n{resBody}");

        using var doc = JsonDocument.Parse(resBody);
        var contentArr = doc.RootElement.GetProperty("content");

        if (contentArr.GetArrayLength() == 0)
            throw new InvalidOperationException("Anthropic svarade utan content.");

        return contentArr[0].GetProperty("text").GetString()?.Trim() ?? "";
    }

    // ─── Parse ──────────────────────────────────────────────────────────────────

    private static bool TryParseResult(
        string raw,
        string shapeKey,
        int floors,
        out HouseGeometry3DResult? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var json = ExtractJsonObject(StripCodeFences(raw));

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var building = ParseBuilding(root, shapeKey, floors);
            result = new HouseGeometry3DResult
            {
                Building  = building,
                Roof      = ParseRoof(root),
                Materials = ParseMaterials(root),
                Facades   = ParseFacadesFromElement(root),
                Volumes   = ParseAndSnapVolumes(root, building),
                Door      = ParseDoor(root),
                Patio     = ParsePatio(root),
                Meta      = ParseMeta(root)
            };
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("3D JSON parse exception: " + ex.Message);
            return false;
        }
    }

    private static Building3D ParseBuilding(JsonElement root, string shapeKey, int floors)
    {
        if (!root.TryGetProperty("building", out var b))
            return new Building3D { Footprint = shapeKey, Floors = floors };

        return new Building3D
        {
            Footprint = GetString(b, "footprint", shapeKey),
            WidthM = GetDouble(b, "widthM", 10),
            DepthM = GetDouble(b, "depthM", 8),
            Floors = GetInt(b, "floors", floors),
            FloorHeightM = GetDouble(b, "floorHeightM", 2.8),
            BasementM = GetDouble(b, "basementM", 0.3)
        };
    }

    private static Roof3D ParseRoof(JsonElement root)
    {
        if (!root.TryGetProperty("roof", out var r))
            return new Roof3D();
        return ParseRoofFromElement(r);
    }

    private static Roof3D ParseRoofFromElement(JsonElement r) => new Roof3D
    {
        Type           = NormalizeRoofType(GetString(r, "type", "gabled")),
        PitchDeg       = Math.Clamp(GetDouble(r, "pitchDeg", 35), 0, 60),
        RidgeDirection = GetString(r, "ridgeDirection", "longitudinal"),
        OverhangM      = Math.Clamp(GetDouble(r, "overhangM", 0.4), 0, 1.5),
        RidgeHeightM   = Math.Clamp(GetDouble(r, "ridgeHeightM", 2.5), 0.5, 6)
    };

    private static string NormalizeRoofType(string raw) =>
        raw.Trim().ToLowerInvariant() switch
        {
            "flat" or "platt" => "flat",
            "hip" or "valmtak" or "valm" => "hip",
            "shed" or "pulpet" or "pulpettak" => "shed",
            _ => "gabled"
        };

    private static Materials3D ParseMaterials(JsonElement root)
    {
        if (!root.TryGetProperty("materials", out var m))
            return new Materials3D();

        return new Materials3D
        {
            FacadeColor     = NormalizeColor(GetString(m, "facadeColor", "#e8e0d0")),
            RoofColor       = NormalizeColor(GetString(m, "roofColor", "#2a2a2a")),
            WindowColor     = NormalizeColor(GetString(m, "windowColor", "#4a6878")),
            TrimColor       = NormalizeColor(GetString(m, "trimColor", "#1a1a1a")),
            FoundationColor = NormalizeColor(GetString(m, "foundationColor", "#888888")),
            FacadeMaterial  = NormalizeFacadeMaterial(GetString(m, "facadeMaterial", "plaster"))
        };
    }

    private static string NormalizeFacadeMaterial(string raw) =>
        raw.Trim().ToLowerInvariant() switch
        {
            "vertical_cladding" or "vertical" or "cladding" or "panel" or "panels" => "vertical_cladding",
            "horizontal_cladding" or "horizontal" or "siding" => "horizontal_cladding",
            "brick" or "tegel" => "brick",
            _ => "plaster"
        };

    private static Door3D? ParseDoor(JsonElement root)
    {
        if (!root.TryGetProperty("door", out var d) || d.ValueKind != JsonValueKind.Object)
            return null;

        var wall = GetString(d, "wall", "front").ToLowerInvariant();
        if (wall is not ("front" or "back" or "left" or "right")) wall = "front";

        return new Door3D
        {
            Wall    = wall,
            XRel    = Math.Clamp(GetDouble(d, "xRel", 0.5), 0.05, 0.95),
            WidthM  = Math.Clamp(GetDouble(d, "widthM", 0.95), 0.7, 1.5),
            HeightM = Math.Clamp(GetDouble(d, "heightM", 2.1), 1.8, 2.4)
        };
    }

    private static Patio3D? ParsePatio(JsonElement root)
    {
        if (!root.TryGetProperty("patio", out var p) || p.ValueKind != JsonValueKind.Object)
            return null;

        var wall = GetString(p, "wall", "front").ToLowerInvariant();
        if (wall is not ("front" or "back" or "left" or "right")) wall = "front";

        var widthM = GetDouble(p, "widthM", 4.0);
        var depthM = GetDouble(p, "depthM", 2.5);
        if (widthM < 0.5 || depthM < 0.5) return null; // no real patio

        return new Patio3D
        {
            Wall   = wall,
            WidthM = Math.Clamp(widthM, 1.0, 20.0),
            DepthM = Math.Clamp(depthM, 0.5, 8.0)
        };
    }

    private static string NormalizeColor(string raw)
    {
        var s = raw?.Trim() ?? "";
        if (s.StartsWith('#') && (s.Length == 7 || s.Length == 4))
            return s.ToLowerInvariant();
        return "#cccccc";
    }

    private static List<Window3D> ParseWindowArray(JsonElement arr)
    {
        var list = new List<Window3D>();
        foreach (var w in arr.EnumerateArray())
        {
            list.Add(new Window3D
            {
                XRel      = Math.Clamp(GetDouble(w, "xRel", 0.5),      0.05, 0.95),
                YFloor    = Math.Max(1, GetInt(w, "yFloor", 1)),
                WidthRel  = Math.Clamp(GetDouble(w, "widthRel", 0.12),  0.04, 0.4),
                HeightRel = Math.Clamp(GetDouble(w, "heightRel", 0.4),  0.1,  0.8)
            });
        }
        return list;
    }

    private static Dictionary<string, List<Window3D>> ParseFacadesFromElement(JsonElement parent)
    {
        var map = new Dictionary<string, List<Window3D>>(StringComparer.OrdinalIgnoreCase);

        if (!parent.TryGetProperty("facades", out var facadesEl)
            || facadesEl.ValueKind != JsonValueKind.Object)
            return map;

        foreach (var fp in facadesEl.EnumerateObject())
        {
            var val = fp.Value;
            List<Window3D> windows;

            if (val.ValueKind == JsonValueKind.Array)
            {
                windows = ParseWindowArray(val);
            }
            else if (val.ValueKind == JsonValueKind.Object
                     && val.TryGetProperty("windows", out var wEl)
                     && wEl.ValueKind == JsonValueKind.Array)
            {
                windows = ParseWindowArray(wEl);
            }
            else continue;

            if (windows.Count > 0)
                map[fp.Name] = windows;
        }

        return map;
    }

    private static List<Volume3D> ParseAndSnapVolumes(JsonElement root, Building3D primary)
    {
        var list = new List<Volume3D>();

        if (!root.TryGetProperty("volumes", out var volsEl)
            || volsEl.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var v in volsEl.EnumerateArray())
        {
            if (v.ValueKind != JsonValueKind.Object) continue;

            var widthM  = Math.Max(1, GetDouble(v, "widthM", 5));
            var depthM  = Math.Max(1, GetDouble(v, "depthM", 4));
            var rawOffX = GetDouble(v, "offsetX", 0);
            var rawOffZ = GetDouble(v, "offsetZ", 0);

            // Snap the volume so its nearest face touches the primary building edge.
            // If the AI offset creates a gap > 0.3 m, correct it.
            var snapX = SnapOffset(rawOffX, primary.WidthM / 2, widthM / 2, gapTolerance: 0.3);
            var snapZ = SnapOffset(rawOffZ, primary.DepthM / 2, depthM / 2, gapTolerance: 0.3);

            list.Add(new Volume3D
            {
                Id           = GetString(v, "id", "volume1"),
                OffsetX      = snapX,
                OffsetZ      = snapZ,
                WidthM       = widthM,
                DepthM       = depthM,
                Floors       = Math.Max(1, GetInt(v, "floors", 1)),
                FloorHeightM = Math.Clamp(GetDouble(v, "floorHeightM", 2.8), 2.0, 4.0),
                Roof         = v.TryGetProperty("roof", out var vRoof)
                                 ? ParseRoofFromElement(vRoof)
                                 : new Roof3D { Type = "gabled", PitchDeg = 28 },
                Facades      = ParseFacadesFromElement(v)
            });
        }

        return list;
    }

    /// <summary>
    /// Corrects a single-axis offset so the volume snaps flush against the primary building edge.
    /// If the raw offset is near-zero (centered), leave it. Otherwise snap it to ±(primaryHalf + volHalf).
    /// </summary>
    private static double SnapOffset(double rawOffset, double primaryHalf, double volHalf, double gapTolerance)
    {
        if (Math.Abs(rawOffset) < primaryHalf * 0.25) return rawOffset; // volume is centered on this axis

        var expectedAbs = primaryHalf + volHalf;
        var gap = Math.Abs(rawOffset) - expectedAbs;

        // Only snap if there's an actual gap (not an overlap either)
        if (gap > gapTolerance)
            return Math.Sign(rawOffset) * expectedAbs;

        return rawOffset;
    }

    private static Meta3D ParseMeta(JsonElement root)
    {
        if (!root.TryGetProperty("meta", out var m))
            return new Meta3D();

        return new Meta3D
        {
            Style = GetString(m, "style", "modern"),
            Description = GetString(m, "description", "")
        };
    }

    private static string GetString(JsonElement obj, string key, string fallback = "")
    {
        if (!obj.TryGetProperty(key, out var el)) return fallback;
        return el.ValueKind == JsonValueKind.String ? el.GetString() ?? fallback : fallback;
    }

    private static double GetDouble(JsonElement obj, string key, double fallback)
    {
        if (!obj.TryGetProperty(key, out var el)) return fallback;
        return el.ValueKind == JsonValueKind.Number ? el.GetDouble() : fallback;
    }

    private static int GetInt(JsonElement obj, string key, int fallback)
    {
        if (!obj.TryGetProperty(key, out var el)) return fallback;
        return el.ValueKind == JsonValueKind.Number ? el.GetInt32() : fallback;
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

    // ─── Prompts ─────────────────────────────────────────────────────────────────

    private static string BuildSystemPrompt() =>
        """
        Du är en 3D-arkitekturanalytiker. Din uppgift är att analysera bilder av ett hus
        och returnera en JSON-beskrivning av husets 3D-geometri.

        KRITISKA OUTPUT-REGLER:
        - Returnera ENBART giltig JSON. Ingen markdown, inga förklaringar, inga kommentarer.
        - Schemat måste vara EXAKT (obs: facades är platta arrayer, INTE nästlade objekt):

        {
          "building": {
            "footprint": "rectangle",
            "widthM": 12.0,
            "depthM": 8.0,
            "floors": 2,
            "floorHeightM": 2.8,
            "basementM": 0.3
          },
          "roof": {
            "type": "gabled",
            "pitchDeg": 38,
            "ridgeDirection": "longitudinal",
            "overhangM": 0.5,
            "ridgeHeightM": 2.8
          },
          "materials": {
            "facadeColor": "#e8e0d0",
            "roofColor": "#2a2a2a",
            "windowColor": "#4a6878",
            "trimColor": "#c8a96e",
            "foundationColor": "#888888",
            "facadeMaterial": "plaster"
          },
          "facades": {
            "front": [
              { "xRel": 0.25, "yFloor": 1, "widthRel": 0.14, "heightRel": 0.40 },
              { "xRel": 0.65, "yFloor": 1, "widthRel": 0.18, "heightRel": 0.45 },
              { "xRel": 0.25, "yFloor": 2, "widthRel": 0.14, "heightRel": 0.40 },
              { "xRel": 0.65, "yFloor": 2, "widthRel": 0.14, "heightRel": 0.40 }
            ],
            "back": [],
            "left": [],
            "right": []
          },
          "volumes": [],
          "door": { "wall": "front", "xRel": 0.35, "widthM": 0.95, "heightM": 2.1 },
          "patio": { "wall": "front", "widthM": 5.0, "depthM": 2.5 },
          "meta": {
            "style": "modern",
            "description": "Modern villa med sadeltak och ljus fasad"
          }
        }

        FÄLTBESKRIVNINGAR:
        - building: beskriver den PRIMÄRA (högsta/största) rektangulära volymen. Alltid "rectangle".
        - building.widthM: uppskattad bredd i meter (5–30 m)
        - building.depthM: uppskattad djup i meter (5–25 m)
        - building.floorHeightM: typiskt 2.7–3.2
        - building.basementM: sockel-höjd (0.2–0.6 m)
        - roof.type: "gabled" (sadeltak) | "flat" (platt) | "hip" (valmtak) | "shed" (pulpettak)
        - roof.pitchDeg: takvinkel i grader (0 för flat, 15–55 för lutande tak)
        - roof.ridgeDirection: "longitudinal" (nock längs husbredden) | "transverse" (längs djupet)
        - roof.ridgeHeightM: nockhöjd ovanför väggrönet (0.5–4.5)
        - roof.overhangM: takutsprång från väggrönet i meter (0.3–0.8, typiskt 0.5)

        ╔══════════════════════════════════════════════════════════════════════════╗
        ║  FASADMATERIAL – KRITISK REGEL: DETEKTERA KORREKT FRÅN BILDEN         ║
        ║                                                                        ║
        ║  materials.facadeMaterial MÅSTE reflektera det FAKTISKA ytskiktet:    ║
        ║                                                                        ║
        ║  "vertical_cladding"   → Stående träpanel / vertikala brädor /        ║
        ║                          stående lockläkt / lodräta linjer på fasaden ║
        ║  "horizontal_cladding" → Liggande träpanel / horisontella brädor /   ║
        ║                          liggande panel / lockpanel                   ║
        ║  "brick"               → Tegel / tegelfasad / mursten                 ║
        ║  "plaster"             → Puts / slät fasad / betong / rappning        ║
        ║                                                                        ║
        ║  Om bilden visar klara lodräta linjer/brädor → "vertical_cladding"   ║
        ║  Om bilden visar klara vågräta linjer/brädor → "horizontal_cladding" ║
        ║  Om tveksamt men huset är nordiskt/skandinavisk → anta träpanel       ║
        ╚══════════════════════════════════════════════════════════════════════════╝

        - materials.facadeColor: dominant fasadfärg som hex (extrahera från bild)
        - materials.roofColor: takfärg som hex
        - materials.trimColor: list-/ramfärg som hex. För trähus: varm träton t.ex. "#c8a96e".
          För mörka hus med stående panel: välj en nyans mörkare/ljusare än fasadfärgen.
        - facades: PLATTA arrayer av fönsterobjekt per fasad (front/back/left/right)
        - window.xRel: horisontell center 0..1 (0=vänster, 1=höger av fasaden)
        - window.yFloor: våning (1=bottenvåning)
        - window.widthRel: fönsterbredd som andel av fasadbredden (0.04..0.4)
        - window.heightRel: fönsterhöjd som andel av våningshöjden (0.1..0.8)

        FÖNSTERPLACERING – läs av bilden noggrant:
        - Placera fönster exakt där de SYNS på bilden, ange rätt xRel och yFloor
        - Storlek: smala fönster widthRel≈0.08, normala≈0.14, breda≈0.22, panorama≈0.35
        - Höjd: normala heightRel≈0.40, höga/franska dörrar ≈0.65

        - door: OBLIGATORISKT – placera ytterdörren på fasad "front"|"back"|"left"|"right".
          xRel: horisontell center 0..1 längs den fasaden. widthM: 0.9–1.2. heightM: 2.0–2.2.
          Om ingen ytterdörr är synlig, placera en rimlig dörr på framsidan.
        - patio: uteplatts-/terrassplatta utanför ytterdörren (null om ingen terrass syns).
          wall: samma fasad som dörren. widthM: plattans bredd längs fasaden. depthM: djup ut från huset.
        - volumes: ANSLUTANDE sekundärvolymer (vingar, entrépartier). Lämna [] om enkelt hus.

          ╔══════════════════════════════════════════════════════════════════╗
          ║  VOLYM-PLACERING – KRITISK REGEL FÖR KORREKT ANSLUTNING        ║
          ║  Primärvolymens centrum = (0, 0) i XZ-planet.                  ║
          ║  En volym MÅSTE ansluta mot primärvolymen – INGEN luftgap.     ║
          ║                                                                 ║
          ║  Korrekt offsetX för vinge bredvid primärvolymen:              ║
          ║    HÖGER:  offsetX = +(primärW/2 + volW/2)                     ║
          ║    VÄNSTER: offsetX = -(primärW/2 + volW/2)                    ║
          ║  Korrekt offsetZ för vinge fram/bak:                           ║
          ║    FRAM:   offsetZ = +(primärD/2 + volD/2)                     ║
          ║    BAK:    offsetZ = -(primärD/2 + volD/2)                     ║
          ║  L-form (vinge bakåt-höger): offsetX = +(primärW/2 + volW/2)  ║
          ║    och offsetZ centreras mot bakkanten av primärvolymen.       ║
          ╚══════════════════════════════════════════════════════════════════╝

          BERÄKNA ALLTID offset med exakta formler ovan.
          Ange ALDRIG ett offsetvärde som skapar ett gap > 0 m.

          EXEMPEL 1 — Vinge direkt till höger (primär 10m bred, vinge 5m bred):
          offsetX = +(10/2 + 5/2) = +7.5  → volymerna delar vägg vid X=+5.
          "volumes": [{ "id": "right_wing", "offsetX": 7.5, "offsetZ": 0.0,
            "widthM": 5.0, "depthM": 6.0, "floors": 1, "floorHeightM": 2.8,
            "roof": { "type": "gabled", "pitchDeg": 28, "ridgeDirection": "longitudinal",
                      "overhangM": 0.5, "ridgeHeightM": 1.6 },
            "facades": { "front": [], "back": [], "left": [], "right": [] } }]

          EXEMPEL 2 — Entréparti centrerat framför (primär 8m djup, entré 3m djupt):
          offsetZ = +(8/2 + 3/2) = +5.5
          "volumes": [{ "id": "entrance", "offsetX": 0.0, "offsetZ": 5.5,
            "widthM": 4.0, "depthM": 3.0, "floors": 1, "floorHeightM": 2.8,
            "roof": { "type": "flat", "pitchDeg": 0, "ridgeDirection": "longitudinal",
                      "overhangM": 0.3, "ridgeHeightM": 0.25 },
            "facades": { "front": [], "back": [], "left": [], "right": [] } }]

          EXEMPEL 3 — L-form: vinge bakåt-höger (primär 10×8 m, vinge 5×6 m):
          Vingen delar bakkanten med primärvolymen:
          offsetX = +(10/2 + 5/2) = +7.5
          offsetZ = -(8/2 - 6/2) = -1.0  ← vingen är centrerad mot primärens bakkant
          "volumes": [{ "id": "rear_wing", "offsetX": 7.5, "offsetZ": -1.0,
            "widthM": 5.0, "depthM": 6.0, "floors": 1, "floorHeightM": 2.8,
            "roof": { "type": "gabled", "pitchDeg": 25, "ridgeDirection": "transverse",
                      "overhangM": 0.5, "ridgeHeightM": 1.4 },
            "facades": { "front": [], "back": [], "left": [], "right": [] } }]

        Analysera bilderna noggrant och följ analysen i instruktionerna. Returnera nu ENBART JSON.
        """;

    private static string BuildUserText(string shapeKey, int floors, string architectureDescription)
    {
        var volumeHint = shapeKey is "lshape" or "ushape"
            ? $"\n5. Huset har formen '{shapeKey}' — beskriv den sekundära volymen (lägre vinge/entréparti) i 'volumes'-arrayen med korrekt offsetX/offsetZ relativt primärvolymens centrum."
            : "";

        return $"""
        Nedan följer en detaljerad arkitektonisk analys av huset baserad på bilderna.
        Använd denna analys tillsammans med bilderna ovan för att generera exakt 3D-geometri.

        === ARKITEKTONISK ANALYS ===
        {architectureDescription}
        === SLUT ANALYS ===

        Kända parametrar:
        - Husform (footprint): {shapeKey}
        - Antal våningar: {floors}

        Fokusera på att omsätta analysen till korrekt JSON-geometri:
        1. Använd de uppskattade dimensionerna (bredd × djup) från analysen
        2. Matcha taktyp, takvinkel och nockriktning exakt mot bilderna
        3. Extrahera färgkoderna (hex) från analysen
        4. Placera fönster enligt de relativa positioner som beskrivs i analysen{volumeHint}

        Returnera ENBART JSON enligt schemat.
        """;
    }
}
