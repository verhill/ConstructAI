using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ConstructAI.Application.Design.Interfaces;
using ConstructAI.Application.Design.Models;
using Microsoft.Extensions.Configuration;

namespace ConstructAI.Infrastructure.Design;

public sealed class ClaudeFloorPlanService : IFloorPlanGenerationService
{
    private sealed record CanonicalFootprintTemplate(
        string ShapeKey,
        int ViewBoxWidth,
        int ViewBoxHeight,
        string FootprintPoints,
        string OrientationHint);

    private static readonly IReadOnlyDictionary<string, CanonicalFootprintTemplate> CanonicalFootprints =
        new Dictionary<string, CanonicalFootprintTemplate>(StringComparer.OrdinalIgnoreCase)
        {
            // L-shape: full-width top bar + lower-right leg. Cutout is lower-left quadrant.
            // Right wall spans full viewBox height (Y=0..800) — one unbroken outer line.
            ["lshape"] = new("lshape", 800, 800, "80,0 720,0 720,800 400,800 400,340 80,340", "L-form med fullt övre fält (hela bredden) och ben nedre-höger. Urtag i nedre-vänster."),
            ["rectangle"] = new("rectangle", 800, 600, "80,80 720,80 720,520 80,520", "Rektangel utan urtag."),
            ["square"] = new("square", 800, 800, "80,80 720,80 720,720 80,720", "Kvadrat utan urtag."),
            ["ushape"] = new("ushape", 900, 800, "80,80 820,80 820,720 600,720 600,320 300,320 300,720 80,720", "U-form med öppning nedåt i mitten."),
        };

    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _model;

    public ClaudeFloorPlanService(HttpClient http, IConfiguration config)
    {
        _http = http;
        _apiKey = config["Claude:ApiKey"]
            ?? throw new InvalidOperationException("Claude:ApiKey saknas i konfigurationen.");
        _model = config["Claude:FloorPlanModel"] ?? "claude-sonnet-4-6";
    }

    public async Task<FloorPlanSvgResult> GenerateFromShapeAsync(
        string? shapeKey,
        string? shapeImageUrl,
        string? conceptImageUrl,
        long conceptPublicId,
        int seed,
        string? userPrompt,
        int? floors,
        double? targetAreaM2,
        CancellationToken ct)
    {
        var effectiveFloors = floors is null or <= 0 ? 2 : floors.Value;
        var canonicalFootprint = GetCanonicalFootprintTemplate(shapeKey);
        var systemPrompt = BuildSystemPrompt(effectiveFloors);
        var userText = BuildUserText(conceptPublicId, seed, userPrompt, effectiveFloors, targetAreaM2, canonicalFootprint);

        var raw = await CallClaudeAsync(systemPrompt, userText, shapeImageUrl, conceptImageUrl, ct);

        Console.WriteLine("=== CLAUDE FLOORPLAN RAW ===");
        Console.WriteLine(raw.Length > 2000 ? raw[..10000] + "…(truncated)" : raw);
        Console.WriteLine("=== END RAW ===");

        if (TryParseResult(raw, out var result) && result!.Floors.Count > 0)
            return ApplyCanonicalFootprint(result, canonicalFootprint);

        // Repair-attempt: resend original context as multi-turn conversation
        var repaired = await CallClaudeRepairAsync(systemPrompt, userText, shapeImageUrl, conceptImageUrl, raw, ct);

        Console.WriteLine("=== CLAUDE FLOORPLAN REPAIR ===");
        Console.WriteLine(repaired.Length > 2000 ? repaired[..10000] + "…(truncated)" : repaired);
        Console.WriteLine("=== END REPAIR ===");

        if (TryParseResult(repaired, out var result2) && result2!.Floors.Count > 0)
            return ApplyCanonicalFootprint(result2, canonicalFootprint);

        throw new InvalidOperationException(
            "Kunde inte generera en giltig SVG-planlösning från Claude (även efter repair).");
    }

    // -------------------------
    // Anthropic API calls
    // -------------------------

    private async Task<string> CallClaudeAsync(
        string systemPrompt,
        string userText,
        string? shapeImageUrl,
        string? conceptImageUrl,
        CancellationToken ct)
    {
        var contentParts = new List<object>();

        if (!string.IsNullOrWhiteSpace(shapeImageUrl))
        {
            contentParts.Add(new
            {
                type = "text",
                text = "Husformsbild (siluett) – planlösningen ska följa denna form:"
            });
            contentParts.Add(new
            {
                type = "image",
                source = new { type = "url", url = shapeImageUrl }
            });
        }

        if (!string.IsNullOrWhiteSpace(conceptImageUrl))
        {
            contentParts.Add(new
            {
                type = "text",
                text = "Konceptbild (exteriör) – använd som visuell referens för proportioner och stil:"
            });
            contentParts.Add(new
            {
                type = "image",
                source = new { type = "url", url = conceptImageUrl }
            });
        }

        contentParts.Add(new { type = "text", text = userText });

        var payload = new
        {
            model = _model,
            max_tokens = 16000,
            system = systemPrompt,
            messages = new[]
            {
                new { role = "user", content = contentParts }
            }
        };

        return await PostToAnthropicAsync(payload, ct);
    }

    private async Task<string> CallClaudeRepairAsync(
        string systemPrompt,
        string userText,
        string? shapeImageUrl,
        string? conceptImageUrl,
        string failedOutput,
        CancellationToken ct)
    {
        // Rebuild the original user content so Claude knows what to generate
        var originalContentParts = new List<object>();

        if (!string.IsNullOrWhiteSpace(shapeImageUrl))
        {
            originalContentParts.Add(new { type = "text", text = "Husformsbild (siluett) – planlösningen ska följa denna form:" });
            originalContentParts.Add(new { type = "image", source = new { type = "url", url = shapeImageUrl } });
        }

        if (!string.IsNullOrWhiteSpace(conceptImageUrl))
        {
            originalContentParts.Add(new { type = "text", text = "Konceptbild (exteriör) – använd som visuell referens för proportioner och stil:" });
            originalContentParts.Add(new { type = "image", source = new { type = "url", url = conceptImageUrl } });
        }

        originalContentParts.Add(new { type = "text", text = userText });

        // Truncate failed output to avoid excessive token use
        var truncatedOutput = failedOutput.Length > 4000 ? failedOutput[..4000] : failedOutput;

        var payload = new
        {
            model = _model,
            max_tokens = 16000,
            system = systemPrompt,
            messages = new object[]
            {
                new { role = "user", content = originalContentParts },
                new { role = "assistant", content = truncatedOutput },
                new
                {
                    role = "user",
                    content = new[]
                    {
                        new
                        {
                            type = "text",
                            text = "Det föregående svaret var ogiltigt JSON eller ofullständigt. Returnera ENBART komplett giltig JSON utan markdown, inga kommentarer."
                        }
                    }
                }
            }
        };

        return await PostToAnthropicAsync(payload, ct);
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

        var text = contentArr[0].GetProperty("text").GetString();
        return text?.Trim() ?? "";
    }

    // -------------------------
    // Parse + JSON repair
    // -------------------------

    // Claude sometimes uses unescaped double quotes for SVG attributes inside JSON strings,
    // breaking JsonDocument.Parse. These regexes convert SVG/CSS double-quoted attrs to single quotes.
    private static readonly Regex RxSvgAttrDoubleQuote =
        new(@"(?<=\s)([\w][\w:-]*)=""([^""<>\r\n\\]*?)""", RegexOptions.Compiled);

    private static readonly Regex RxCssSelectorDoubleQuote =
        new(@"\[(\w[\w-]*)=""([^""\]\\]*?)""\]", RegexOptions.Compiled);

    private static string RepairSvgDoubleQuotes(string s)
    {
        s = RxSvgAttrDoubleQuote.Replace(s, "$1='$2'");
        s = RxCssSelectorDoubleQuote.Replace(s, "[$1='$2']");
        return s;
    }

    private static bool TryParseResult(string raw, out FloorPlanSvgResult? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var json = ExtractJsonObject(StripCodeFences(raw));

        // Attempt 1: parse as-is
        if (TryParseJson(json, out result))
            return true;

        Console.WriteLine("Attempt 1 failed – trying SVG double-quote repair.");

        // Attempt 2: repair unescaped SVG/CSS attribute double quotes, then re-parse
        var repairedJson = RepairSvgDoubleQuotes(json);
        if (TryParseJson(repairedJson, out result))
        {
            Console.WriteLine("Parse succeeded after SVG quote repair.");
            return true;
        }

        Console.WriteLine("TryParseResult: both attempts failed.");
        return false;
    }

    private static bool TryParseJson(string json, out FloorPlanSvgResult? result)
    {
        result = null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("floors", out var floorsEl))
                return false;

            var floors = new List<FloorPlanSvgLevel>();
            foreach (var f in floorsEl.EnumerateArray())
            {
                var level = f.TryGetProperty("level", out var lvlEl) ? lvlEl.GetInt32() : 0;
                var label = f.TryGetProperty("label", out var lblEl) ? lblEl.GetString() ?? "" : "";
                var svgContent = f.TryGetProperty("svgContent", out var svgEl) ? svgEl.GetString() ?? "" : "";

                if (string.IsNullOrWhiteSpace(svgContent)) continue;

                floors.Add(new FloorPlanSvgLevel
                {
                    Level = level,
                    Label = label,
                    SvgContent = svgContent
                });
            }

            if (floors.Count == 0) return false;

            var roomData = ParseRoomPanels(root);
            var layoutMeta = ParseLayoutMeta(root);

            result = new FloorPlanSvgResult
            {
                Floors = floors,
                RoomData = roomData,
                LayoutMeta = layoutMeta
            };
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("JSON parse exception: " + ex.Message);
            return false;
        }
    }

    private static Dictionary<string, FloorPlanSvgRoomPanel> ParseRoomPanels(JsonElement root)
    {
        var map = new Dictionary<string, FloorPlanSvgRoomPanel>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("roomData", out var roomDataEl) || roomDataEl.ValueKind != JsonValueKind.Object)
            return map;

        foreach (var property in roomDataEl.EnumerateObject())
        {
            var roomId = property.Name?.Trim();
            if (string.IsNullOrWhiteSpace(roomId) || property.Value.ValueKind != JsonValueKind.Object)
                continue;

            var panel = new FloorPlanSvgRoomPanel
            {
                Id = roomId,
                Title = GetString(property.Value, "title"),
                Area = GetString(property.Value, "area"),
                HeaderColor = GetString(property.Value, "headerColor"),
                LevelLabel = GetString(property.Value, "levelLabel"),
                Note = GetString(property.Value, "note"),
                Details = ParseDetails(property.Value),
                Features = ParseStringArray(property.Value, "features")
            };

            if (string.IsNullOrWhiteSpace(panel.Title))
                panel.Title = GetString(property.Value, "label");

            map[roomId] = panel;
        }

        return map;
    }

    private static FloorPlanSvgLayoutMeta? ParseLayoutMeta(JsonElement root)
    {
        if (!root.TryGetProperty("layoutMeta", out var metaEl) || metaEl.ValueKind != JsonValueKind.Object)
            return null;

        return new FloorPlanSvgLayoutMeta
        {
            Title = GetString(metaEl, "title", "Planritning"),
            Subtitle = GetString(metaEl, "subtitle"),
            DefaultPanelTitle = GetString(metaEl, "defaultPanelTitle", "Planritning"),
            DefaultPanelDescription = GetString(metaEl, "defaultPanelDescription"),
            DefaultPanelStats = GetString(metaEl, "defaultPanelStats"),
            HintText = GetString(metaEl, "hintText")
        };
    }

    private static List<FloorPlanSvgDetailRow> ParseDetails(JsonElement roomEl)
    {
        var rows = new List<FloorPlanSvgDetailRow>();
        if (!roomEl.TryGetProperty("details", out var detailsEl) || detailsEl.ValueKind != JsonValueKind.Array)
            return rows;

        foreach (var item in detailsEl.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;

            var label = GetString(item, "label");
            var value = GetString(item, "value");
            if (string.IsNullOrWhiteSpace(label) && string.IsNullOrWhiteSpace(value))
                continue;

            rows.Add(new FloorPlanSvgDetailRow
            {
                Label = label,
                Value = value
            });
        }

        return rows;
    }

    private static List<string> ParseStringArray(JsonElement obj, string propertyName)
    {
        var values = new List<string>();
        if (!obj.TryGetProperty(propertyName, out var arrEl) || arrEl.ValueKind != JsonValueKind.Array)
            return values;

        foreach (var item in arrEl.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String) continue;
            var value = item.GetString()?.Trim();
            if (!string.IsNullOrWhiteSpace(value))
                values.Add(value);
        }

        return values;
    }

    private static string GetString(JsonElement obj, string propertyName, string fallback = "")
    {
        if (!obj.TryGetProperty(propertyName, out var valueEl))
            return fallback;

        return valueEl.ValueKind switch
        {
            JsonValueKind.String => valueEl.GetString() ?? fallback,
            JsonValueKind.Number => valueEl.ToString(),
            _ => fallback
        };
    }

    private static CanonicalFootprintTemplate? GetCanonicalFootprintTemplate(string? shapeKey)
    {
        if (string.IsNullOrWhiteSpace(shapeKey))
            return null;

        return CanonicalFootprints.TryGetValue(shapeKey.Trim(), out var template) ? template : null;
    }

    private static FloorPlanSvgResult ApplyCanonicalFootprint(
        FloorPlanSvgResult result,
        CanonicalFootprintTemplate? template)
    {
        if (template is null || result.Floors.Count == 0)
            return result;

        foreach (var floor in result.Floors)
        {
            if (string.IsNullOrWhiteSpace(floor.SvgContent))
                continue;

            floor.SvgContent = ApplyCanonicalFootprintToSvg(floor.SvgContent, template);
        }

        return result;
    }

    private static string ApplyCanonicalFootprintToSvg(string svgContent, CanonicalFootprintTemplate template)
    {
        var svg = svgContent;

        svg = Regex.Replace(
            svg,
            @"viewBox\s*=\s*(['""])[^'""]*\1",
            m => $"viewBox={m.Groups[1].Value}0 0 {template.ViewBoxWidth} {template.ViewBoxHeight}{m.Groups[1].Value}",
            RegexOptions.IgnoreCase);

        if (!Regex.IsMatch(svg, @"preserveAspectRatio\s*=", RegexOptions.IgnoreCase))
        {
            svg = Regex.Replace(
                svg,
                @"<svg\b",
                "<svg preserveAspectRatio='xMidYMid meet'",
                RegexOptions.IgnoreCase);
        }

        svg = Regex.Replace(
            svg,
            @"(<polygon\b[^>]*class='[^']*\bfootprint\b[^']*'[^>]*\bpoints=')[^']*(')",
            $"$1{template.FootprintPoints}$2",
            RegexOptions.IgnoreCase);

        svg = Regex.Replace(
            svg,
            @"(<polygon\b[^>]*class=""[^""]*\bfootprint\b[^""]*""[^>]*\bpoints="")[^""]*("")",
            $"$1{template.FootprintPoints}$2",
            RegexOptions.IgnoreCase);

        return svg;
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

    // -------------------------
    // Prompts
    // -------------------------

    private static string BuildSystemPrompt(int floors)
    {
        return
$@"Du är en arkitektassistent som genererar interaktiva SVG-planlösningar i ett ljust, professionellt arkitektrit-utseende.

Du får en bild på husformens siluett (rektangel / kvadrat / L-form / U-form).
Din uppgift är att skapa en komplett planlösning för ett {floors}-våningshus
som exakt följer den husformen.

KRITISKA OUTPUT-REGLER:
- Returnera ENBART giltig JSON. Ingen markdown, inga förklaringar.
- CITATTECKEN-REGEL (ABSOLUT KRITISK): Inuti svgContent-strängar, använd ALLTID enkla
  citattecken (') för SVG-attribut och CSS-väljare. ALDRIG dubbla citattecken inuti SVG/CSS.
  FEL:  class=""room""                RÄTT: class='room'
  FEL:  fill=""#2a2a2a""              RÄTT: fill='#2a2a2a'
  FEL:  [data-room-type=""living""]   RÄTT: [data-room-type='living']
  Dubbla citattecken inuti JSON-strängar förstör hela svaret och kan inte parsas!
- Schemat måste vara EXAKT:
{{
  ""layoutMeta"": {{
    ""title"": ""Planritning"",
    ""subtitle"": ""L-formad platta · Bottenplan · ~185 m²"",
    ""defaultPanelTitle"": ""Planritning"",
    ""defaultPanelDescription"": ""Klicka på ett rum för detaljer."",
    ""defaultPanelStats"": ""Total yta: ~185 m²\nBoyta: ~155 m²"",
    ""hintText"": ""Klicka på ett rum""
  }},
  ""floors"": [
    {{
      ""level"": 1,
      ""label"": ""Bottenvåning"",
      ""svgContent"": ""<svg viewBox='0 0 1000 800' xmlns='http://www.w3.org/2000/svg' preserveAspectRatio='xMidYMid meet'>...</svg>""
    }}
  ],
  ""roomData"": {{
    ""hall"": {{
      ""id"": ""hall"",
      ""title"": ""Hall / Entré"",
      ""area"": ""8 m²"",
      ""headerColor"": ""#a07838"",
      ""levelLabel"": ""Bottenplan"",
      ""details"": [{{ ""label"": ""Yta"", ""value"": ""8 m²"" }}, {{ ""label"": ""Golv"", ""value"": ""Kakel"" }}],
      ""features"": [""Kapprum"", ""Koppling till garage""],
      ""note"": ""Kort designnotering.""
    }}
  }}
}}
- level: börja på 1 (bottenvåning), öka med 1 per våning.
- label: svenska etiketter (""Bottenvåning"", ""Övervåning 1"", osv.)
- svgContent: komplett SVG-markup som en enda JSON-sträng (alla citattecken escaped som \""  eller använd enkla citattecken i SVG-attribut).
- roomData: objekt/dictionary där nyckeln = data-room-id i SVG.
- layoutMeta: titel/subtitel/default-panel/hint för UI.

━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
SVG-UTSEENDE: PROFESSIONELLT ARKITEKTRIT
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
Stila SVG:n som en professionell arkitektonisk planritning:
beige bakgrund, solida mörka ytterväggar, golvtexturer per rumstyp,
möbelsilhuetter och tydliga etiketter.

SKALA: 1 meter ≈ 60 pixlar. Typisk viewBox 700–1200 px bred.

LAGER I RÄTT ORDNING (bottom → top):
  1.  Bakgrund
  2.  <defs> med golvmönster
  3.  Fotavtryck (fill=none – bara väggstrecket)
  4.  Golvfyllningar per rum (texturer)
  5.  Rumsgrupper (interaktiva, transparenta)
  6.  Möbelsilhuetter
  7.  Innerväggar
  8.  Fönster (INGA gap – bara linjer ovanpå väggen)
  9.  Dörrar
  10. Dimensioner + kompassros
  11. <style>

SVG-KRAV (MÅSTE FÖLJAS):

1. SVG-rot:
   <svg viewBox='0 0 W H' xmlns='http://www.w3.org/2000/svg' preserveAspectRatio='xMidYMid meet'>

2. <defs> DIREKT efter <svg> (OBLIGATORISKT):
<defs>
  <pattern id='pwood' x='0' y='0' width='10' height='80' patternUnits='userSpaceOnUse'>
    <rect width='10' height='80' fill='#d4b896'/>
    <line x1='0' y1='0' x2='10' y2='0' stroke='#b89060' stroke-width='0.8' opacity='0.4'/>
    <line x1='0' y1='20' x2='10' y2='20' stroke='#9a6830' stroke-width='0.5' opacity='0.25'/>
    <line x1='0' y1='45' x2='10' y2='45' stroke='#c09050' stroke-width='0.4' opacity='0.2'/>
    <line x1='0' y1='65' x2='10' y2='65' stroke='#b89060' stroke-width='0.3' opacity='0.15'/>
  </pattern>
  <pattern id='pktile' x='0' y='0' width='28' height='28' patternUnits='userSpaceOnUse'>
    <rect width='28' height='28' fill='#cddec6'/>
    <rect width='28' height='28' fill='none' stroke='#a8c49a' stroke-width='1'/>
  </pattern>
  <pattern id='pbtile' x='0' y='0' width='18' height='18' patternUnits='userSpaceOnUse'>
    <rect width='18' height='18' fill='#c8d8e4'/>
    <rect width='18' height='18' fill='none' stroke='#a0b8cc' stroke-width='0.8'/>
  </pattern>
  <pattern id='ptile' x='0' y='0' width='30' height='30' patternUnits='userSpaceOnUse'>
    <rect width='30' height='30' fill='#e4dcd0'/>
    <rect width='30' height='30' fill='none' stroke='#c8c0b4' stroke-width='0.8'/>
  </pattern>
  <pattern id='pfloor' x='0' y='0' width='40' height='40' patternUnits='userSpaceOnUse'>
    <rect width='40' height='40' fill='#f0ece4'/>
    <rect width='40' height='40' fill='none' stroke='#e0d8cc' stroke-width='0.5'/>
  </pattern>
</defs>

3. Bakgrund: <rect width='W' height='H' fill='#e8e4dc'/>

4. Fotavtryck (fill='none' – INGA GAP för fönster):
   <polygon class='footprint' points='...' fill='none' stroke='#2a2a2a' stroke-width='26' stroke-linejoin='miter'/>
   fill='none': väggen visas enbart som strecket, inget fyllningsfärg.
   Tracera EXAKT husformens siluett (L/U/rektangel/kvadrat).

5. Golvfyllning per rum (FÖRE rumsgrupper, ingen klass/data-attribut):
   Rita en <rect> med EXAKT samma x/y/width/height som respektive rum:
   living/vardagsrum  → <rect ... fill='url(#pwood)' opacity='0.65' pointer-events='none'/>
   kitchen/kök        → <rect ... fill='url(#pktile)' opacity='0.70' pointer-events='none'/>
   bedroom/sovrum     → <rect ... fill='url(#pwood)' opacity='0.52' pointer-events='none'/>
   bathroom/badrum    → <rect ... fill='url(#pbtile)' opacity='0.72' pointer-events='none'/>
   hall               → <rect ... fill='url(#ptile)' opacity='0.55' pointer-events='none'/>
   stairs/laundry     → <rect ... fill='url(#ptile)' opacity='0.50' pointer-events='none'/>
   storage/garage     → <rect ... fill='url(#pfloor)' opacity='0.65' pointer-events='none'/>

6. Varje rum = <g>-element med DESSA attribut (alla obligatoriska):
   data-room-id='unikt-id'
   data-room-label='Rumsnamn på svenska'
   data-room-type='living|kitchen|bedroom|bathroom|hall|stairs|storage|laundry'
   data-area-m2='areavärde'
   class='room room-TYPE'
   Innehåll:
     <rect x='...' y='...' width='...' height='...' class='room-shape'/>
     <text class='room-label' x='cx' y='cy-7' text-anchor='middle'>RUMSNAMN</text>
     <text class='room-area' x='cx' y='cy+9' text-anchor='middle'>X m²</text>
   data-room-id MÅSTE matcha en nyckel i roomData.

7. Möbelsilhuetter (EFTER rumsgrupper, pointer-events='none' på allt):
   Sovrum – säng längs en vägg:
     <rect x='bx' y='by' width='bw' height='bh' rx='3'
           fill='#e8e0d4' stroke='#c8c0b4' stroke-width='1' pointer-events='none'/>
     <rect x='bx' y='by' width='bw' height='18' rx='2'
           fill='#d0c8bc' pointer-events='none'/>
   Badrum – badkar + WC + tvättställ:
     <rect x='tx' y='ty' width='52' height='90' rx='7'
           fill='#d8e8ec' stroke='#a8c0c8' stroke-width='1.5' pointer-events='none'/>
     <rect x='tx+5' y='ty+5' width='42' height='72' rx='5'
           fill='#b8d0d8' opacity='0.6' pointer-events='none'/>
     <ellipse cx='wcx' cy='wcy' rx='13' ry='17'
              fill='#e0e8ec' stroke='#b0c8cc' stroke-width='1.5' pointer-events='none'/>
     <rect x='snx' y='sny' width='26' height='20' rx='3'
           fill='#d8e4e8' stroke='#b0c0c4' stroke-width='1.5' pointer-events='none'/>
   Kök – bänklinje längs en vägg + diskho:
     <rect x='cx' y='cy' width='cw' height='24' rx='2'
           fill='#d8d0c0' stroke='#c0b8a8' stroke-width='1' pointer-events='none'/>
     <rect x='sx' y='sy' width='36' height='18' rx='3'
           fill='#b8c8d0' stroke='#98a8b0' stroke-width='1' pointer-events='none'/>

8. Innerväggar (EFTER möbler):
   <line class='interior-wall' x1='...' y1='...' x2='...' y2='...'/>

9. Fönster – TVÅ parallella linjer PÅ ytterväggen, INGA gap:
   <!-- yttre linje -->
   <line stroke='#a8c8d8' stroke-width='5' stroke-linecap='butt'
         x1='...' y1='...' x2='...' y2='...' pointer-events='none'/>
   <!-- inre linje 4px inåt, tunnare -->
   <line stroke='#a8c8d8' stroke-width='2' stroke-linecap='butt' opacity='0.55'
         x1='...' y1='...' x2='...' y2='...' pointer-events='none'/>
   INGEN <line stroke='#e8e4dc'> – inga gap i ytterväggen!

10. Dörrar (gap i innervägg + dörrbåge):
    <line stroke='#e8e4dc' stroke-width='12' stroke-linecap='butt'
          x1='...' y1='...' x2='...' y2='...' pointer-events='none'/>
    <path class='door-arc' d='M x1,y1 A r,r 0 0,1 x2,y2'/>

11. Dimensionslinjer (utanför footprint ~25px från kanten):
    <line class='dim-line' x1='...' y1='...' x2='...' y2='...'/>
    <line class='dim-tick' x1='...' y1='...' x2='...' y2='...'/>
    <text class='dim-text' x='...' y='...' text-anchor='middle'>X,Y m</text>

12. Kompassros (ledigt hörn, ex. övre högra):
    <circle cx='...' cy='...' r='22' fill='white' stroke='#ccc' stroke-width='1.5'/>
    <polygon points='cx,cy-18 cx-5,cy+8 cx,cy+4 cx+5,cy+8' fill='#2a2a2a'/>
    <text x='cx' y='cy-22' text-anchor='middle' font-size='10' font-weight='bold' fill='#2a2a2a'>N</text>

13. <style>-tagg INUTI SVG (EXAKT dessa regler):
<style>
.room-shape {{ fill: transparent; stroke: #2a2a2a; stroke-width: 12; stroke-linejoin: miter; cursor: pointer; }}
.room:hover .room-shape {{ fill: rgba(200,184,138,0.42) !important; stroke: #2a2a2a; stroke-width: 12; }}
.room.selected .room-shape {{ fill: rgba(200,184,138,0.58) !important; stroke: #c8b88a; stroke-width: 13; }}
.room-label {{ font-family: system-ui,sans-serif; font-size: 13px; fill: #555; font-weight: 500; pointer-events: none; letter-spacing: 1px; text-transform: uppercase; }}
.room-area {{ font-family: system-ui,sans-serif; font-size: 10px; fill: #888; pointer-events: none; }}
.footprint {{ pointer-events: none; }}
.interior-wall {{ stroke: #2a2a2a; stroke-width: 12; stroke-linecap: square; fill: none; pointer-events: none; }}
.door-arc {{ fill: none; stroke: #555; stroke-width: 1.5; stroke-dasharray: 4,3; pointer-events: none; }}
.dim-line {{ stroke: #888; stroke-width: 1; fill: none; pointer-events: none; }}
.dim-tick {{ stroke: #888; stroke-width: 1.5; pointer-events: none; }}
.dim-text {{ font-family: system-ui,sans-serif; font-size: 10px; fill: #666; pointer-events: none; }}
</style>

━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
TÄCKNINGSKRAV – OBLIGATORISKT:
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
VARJE yta innanför fotavtrycket MÅSTE tilldelas ett namngivet rum med label.
- Varje <rect> i steg 5 (golvfyllning) MÅSTE ha ett matchande <g data-room-id='...'> i steg 6
  med EXAKT samma x/y/width/height på sin inre <rect class='room-shape'>.
- Inga tomma, onamngivna eller omärkta ytor innanför fotavtrycket är tillåtna.
- Om ett rum är stort (t.ex. Vardagsrum > 20 m²) ska det ÄNDÅ ha ett fullständigt rum-element med label.
- Kontrollera att rumrects täcker hela fotavtryckets inre yta utan glapp.

━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
FUNKTION PER VÅNING:
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
- Bottenvåning (level 1): Hall (hall) + Trappa (stairs) + Vardagsrum (living) + Kök (kitchen) + WC/Badrum (bathroom). Eventuellt: Tvättstuga (laundry), Förråd (storage).
- Övervåning (level 2+): Hall/landing (hall) + Trappa (stairs) + Sovrum (bedroom) x 2-4 + Badrum (bathroom).
- Trappans position ska vara ungefär densamma på alla våningar.
- Inga rum ska överlappa. Alla rum ska vara innanför fotavtrycket.
- KRITISKT: Hela fotavtryckets inre yta måste vara täckt av rum – inga tomma ytor.
- Bottenplan MÅSTE minst innehålla: Hall, Vardagsrum (>20 m²), Kök, Badrum/WC, Trappa.

SVENSKA RUMSNAMN I SVG-ETIKETT (text-transform:uppercase i CSS):
living→Vardagsrum, kitchen→Kök, bedroom→Sovrum, bathroom→Badrum,
hall→Hall, stairs→Trappa, storage→Förråd, laundry→Tvättstuga

ROOMDATA HEADERCOLOR PER TYP:
living→""#8a7a50"", kitchen→""#5a7a4a"", bedroom→""#4a6a8a"",
bathroom→""#386878"", hall→""#a07838"", stairs→""#6a6060"",
storage→""#606060"", laundry→""#5a6878""

ROOMDATA DETAILS: inkludera minst: Yta, Takhöjd, Golv, Orientering.
ROOMDATA FEATURES: 3–5 taggar per rum.
ROOMDATA NOTE: 1–2 meningar om rummets funktion och läge.

Returnera nu ENBART JSON (layoutMeta + floors + roomData). Inga kommentarer, ingen markdown.";
    }

    private static string BuildUserText(
        long conceptPublicId,
        int seed,
        string? userPrompt,
        int floors,
        double? targetAreaM2,
        CanonicalFootprintTemplate? canonicalFootprint)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"conceptId: {conceptPublicId}");
        sb.AppendLine($"seed: {seed}");
        sb.AppendLine($"Antal våningar: {floors}");

        if (targetAreaM2 is > 10)
        {
            var footprint = targetAreaM2.Value / Math.Max(1, floors);
            sb.AppendLine($"Total målarea: {targetAreaM2:0.#} m²");
            sb.AppendLine($"Bottenplanarea per våning: ca {footprint:0.#} m²");
        }
        else
        {
            sb.AppendLine("Välj en rimlig storlek baserad på husformen (vanligt: 60–90 m² per våning).");
        }

        sb.AppendLine();
        sb.AppendLine("Användarens önskemål:");
        sb.AppendLine(string.IsNullOrWhiteSpace(userPrompt) ? "(inga specifika önskemål)" : userPrompt.Trim());

        sb.AppendLine();
        if (canonicalFootprint is not null)
        {
            sb.AppendLine("OBLIGATORISK HUSFORM (måste följas exakt, ingen spegling/rotation):");
            sb.AppendLine($"shapeKey: {canonicalFootprint.ShapeKey}");
            sb.AppendLine($"viewBox: 0 0 {canonicalFootprint.ViewBoxWidth} {canonicalFootprint.ViewBoxHeight}");
            sb.AppendLine($"footprint polygon: <polygon class='footprint' points='{canonicalFootprint.FootprintPoints}' fill='none' stroke='#2a2a2a' stroke-width='26' stroke-linejoin='miter'/>");
            sb.AppendLine($"orientering: {canonicalFootprint.OrientationHint}");
            sb.AppendLine("Kopiera EXAKT dessa points till <polygon class='footprint'> på ALLA våningar. Inga modifieringar.");
            sb.AppendLine();
            sb.AppendLine(GetRoomPlacementZones(canonicalFootprint.ShapeKey));
        }
        sb.AppendLine("Generera nu JSON med layoutMeta + floors + roomData för alla våningar. Enbart JSON.");

        return sb.ToString();
    }

    /// <summary>
    /// Returns explicit pixel-level room placement constraints based on the canonical footprint.
    /// Wall stroke-width is 18px → inner edge starts 9px inside each outer boundary.
    /// </summary>
    private static string GetRoomPlacementZones(string shapeKey) =>
        shapeKey.Trim().ToLowerInvariant() switch
        {
            // footprint: 80,0 720,0 720,800 400,800 400,340 80,340  viewBox 800×800
            // Upper bar (full width): x=80..720, y=0..340  |  Lower-right leg: x=400..720, y=340..800
            // Inner polygon (inset 26px): 106,26 694,26 694,774 426,774 426,314 106,314
            // innerhörnet-höger.Y (314) == övre-del.bottomY (314) — ingen gap
            "lshape" =>
                "PLACERINGSZONER – KRITISKT (inga rum utanför dessa gränser):\n" +
                "  Övre fält (hel bredd):   rum-rect x-område [106..694], y-område [26..314]\n" +
                "  Nedre ben (höger):        rum-rect x-område [426..694], y-område [314..774]\n" +
                "  HELT FÖRBJUDET (urtaget): x=[106..426], y=[314..774] – inga rum, inga väggar här!\n" +
                "  Innerhörn: rita en horisontell interior-wall vid y=314 (x=106..426) och\n" +
                "             en vertikal interior-wall vid x=426 (y=314..774) om de avgränsar rum.\n" +
                "\n" +
                "OBLIGATORISKA RUM PER BLOCK (täck hela inre ytan, inga glapp):\n" +
                "  Övre fält MÅSTE innehålla: Hall + Kök + Vardagsrum (täcker hela övre fältets bredd).\n" +
                "    Kombinerade rumrects i övre fältet ska täcka hela [106..694] × [26..314].\n" +
                "  Nedre ben MÅSTE innehålla: Badrum/WC + Trappa + minst 1 till (Tvättstuga/Förråd).\n" +
                "    Alla rum i nedre benet ska täcka hela [426..694] × [314..774].\n",

            // footprint: 80,80 820,80 820,720 600,720 600,320 300,320 300,720 80,720  viewBox 900×800
            // Left arm: x=80..300, y=80..720  |  Right arm: x=600..820, y=80..720  |  Top: x=80..820, y=80..320
            "ushape" =>
                "PLACERINGSZONER – KRITISKT:\n" +
                "  Vänster arm:  rum-rect x=[89..291], y=[89..711]\n" +
                "  Höger arm:    rum-rect x=[609..811], y=[89..711]\n" +
                "  Topp-mitten:  rum-rect x=[289..611], y=[89..311]\n" +
                "  HELT FÖRBJUDET (innergård): x=[289..611], y=[311..720] – inga rum här!\n",

            // footprint: 80,80 720,80 720,520 80,520  viewBox 800×600
            "rectangle" =>
                "PLACERINGSZONER: alla rum innanför [89..711] × [89..511].\n",

            // footprint: 80,80 720,80 720,720 80,720  viewBox 800×800
            "square" =>
                "PLACERINGSZONER: alla rum innanför [89..711] × [89..711].\n",

            _ => "Placera alla rum innanför fotavtrycket, 9px innanför ytterväggarna.\n"
        };
}
