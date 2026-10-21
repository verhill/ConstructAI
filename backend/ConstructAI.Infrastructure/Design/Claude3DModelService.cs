using System.Text;
using System.Text.Json;
using ConstructAI.Application.Design.Interfaces;
using ConstructAI.Application.Design.Models;
using ConstructAI.Infrastructure.Common;
using Microsoft.Extensions.Configuration;

namespace ConstructAI.Infrastructure.Design;

/// <summary>
/// LEGACY pipeline — called by DesignController (POST /api/design/{ref}/model3d).
/// Returns HouseGeometry3D for the old House3DViewer rendering path.
/// Do NOT use for the new House3D pipeline (House3DController / House3DModel).
/// </summary>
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
        var systemPrompt = BuildSystemPrompt(shapeKey);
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

    /// <summary>
    /// Bygger en Cloudinary-transformerad URL som beskär bildens vänstra halva
    /// (där den synliga sidofasaden/gaveln alltid ligger) och skalar upp den.
    /// Returnerar null om bilden inte ligger på Cloudinary.
    /// </summary>
    private static string? TryBuildGableCropUrl(string conceptImageUrl)
    {
        const string marker = "/image/upload/";
        var idx = conceptImageUrl.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null;
        var insertAt = idx + marker.Length;
        // c_crop med decimaler = relativ andel av originalet; g_west = vänster, vertikalt centrerad.
        // w_2400: opus-4-8 hanterar upp till 2576 px långsida — maximera pixlarna för fönsterräkning.
        return conceptImageUrl[..insertAt]
             + "c_crop,g_west,w_0.5,h_0.7/c_scale,w_2400/"
             + conceptImageUrl[insertAt..];
    }

    /// <summary>
    /// Bygger en Cloudinary-transformerad URL som beskär bildens högra/centrala del
    /// (framsidans mitt och högra kant) och skalar upp den. Används för att verifiera
    /// fönsterpositioner och glaspartiers exakta kantläge på framsidan — modellen
    /// tenderar annars att "visuellt centrera" hörnförankrade glaspartier.
    /// Returnerar null om bilden inte ligger på Cloudinary.
    /// </summary>
    private static string? TryBuildFrontRightCropUrl(string conceptImageUrl)
    {
        const string marker = "/image/upload/";
        var idx = conceptImageUrl.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null;
        var insertAt = idx + marker.Length;
        // c_crop med decimaler = relativ andel av originalet; g_east = höger, vertikalt centrerad.
        // w_2400: opus-4-8 hanterar upp till 2576 px långsida — maximera pixlarna för kantläge.
        return conceptImageUrl[..insertAt]
             + "c_crop,g_east,w_0.6,h_0.7/c_scale,w_2400/"
             + conceptImageUrl[insertAt..];
    }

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

        // Gaveln/sidofasaden ligger alltid i bildens vänstra del (Imagen-kompositionen
        // är låst till vänster framhörn) men är liten i helbilden — modellen slår ihop
        // fönsterpar och missar dörrar. En uppskalad Cloudinary-beskärning av vänstra
        // halvan ger tillräckligt med pixlar för exakt räkning.
        var gableCropUrl = TryBuildGableCropUrl(conceptImageUrl);
        if (gableCropUrl is not null)
        {
            contentParts.Add(new { type = "text", text = "Uppskalad beskärning (2400 px bred) av konceptbildens VÄNSTRA del (sidofasaden/gaveln + framsidans vänstra kant) – använd den FULLA upplösningen för att räkna sidofasadens fönster EXAKT (antal per våning, par, dörrar):" });
            contentParts.Add(new { type = "image", source = new { type = "url", url = gableCropUrl } });
        }

        // Hörnförankrade glaspartier på framsidan centreras annars "visuellt" av modellen.
        // En uppskalad beskärning av höger/central del ger pixlar nog för exakt kantläge.
        var frontRightCropUrl = TryBuildFrontRightCropUrl(conceptImageUrl);
        if (frontRightCropUrl is not null)
        {
            contentParts.Add(new { type = "text", text = "Uppskalad beskärning (2400 px bred) av konceptbildens HÖGRA och CENTRALA del (framsidans mitt och höger) — använd den FULLA upplösningen för att verifiera fönsterpositioner, fönsterproportioner och glaspartiers exakta kantläge på framsidan. Fönster i bildens högra del ska också räknas:" });
            contentParts.Add(new { type = "image", source = new { type = "url", url = frontRightCropUrl } });
        }

        if (!string.IsNullOrWhiteSpace(shapeImageUrl))
        {
            contentParts.Add(new { type = "text", text = "Husplatta/fotavtryck – referensbild för husformens grundplan:" });
            contentParts.Add(new { type = "image", source = new { type = "url", url = shapeImageUrl } });
        }

        contentParts.Add(new
        {
            type = "text",
            text = $"""
            Analysera bilderna ovan och beskriv husets arkitektur i detalj.
            Husform (footprint): {shapeKey}, antal våningar: {floors}.

            Beskriv specifikt:
            1. Husvolymer och proportioner: uppskattad bredd × djup i meter, primär volym och eventuella tillbyggnader/vingar

            2. Taktyp (sadeltak/platt tak/valmtak/pulpettak), ungefärlig takvinkel i grader, nockriktning, takutsprång

            3. Fasadfärger (dominanta hex-värden): fasad, tak, fönster, trim, sockel

            4. FÖNSTERANALYS – viktigast:
               Konceptbilden visar husets FRAMSIDA (front) + en delvis synlig SIDOFASAD/gavel
               till VÄNSTER i bilden (nyckel: left).
               För varje fönster på FRAMSIDAN, ange:
                 - xRel: horisontell mittposition som bråkdel av HELA fasadbredden (0=vänster, 1=höger)
                   Exempel: fasad 12 m bred, fönster 2 m från vänster → xRel ≈ 0.17.
                   Räkna fönstren VÅNING FÖR VÅNING, från vänster till höger, och ange xRel i samma ordning.
                   HELA BREDDEN: räkna ända till fasadens HÖGRA kant — fönster till höger om
                   entrén eller i en framskjuten vinge hör också till framsidan och ska listas
                   med sina verkliga xRel (det högraste fönstret har ofta xRel 0.80–0.95).
                   Komprimera ALDRIG positionerna mot vänster/mitten.
                   KANTKONTROLL för stora partier: ett parti som BÖRJAR vid fasadens vänstra kant
                   har xRel ≈ widthRel/2 (inte 0.4–0.5). Centrera ALDRIG ett parti som i bilden
                   sitter förskjutet mot ena kanten/hörnet.
                 - yFloor: vilken våning (1=bottenvåning, 2=övervåning)
                 - Storlek: ungefärlig bredd och höjd som andel av fasad
                 - PROPORTIONSKLASS (avgör heightRel): heightRel är fönstrets höjd som andel av
                   EN VÅNINGS höjd (≈2.8 m) — ALDRIG som andel av hela fasadens höjd.
                   Klassa varje fönster efter formen du SER i bilden:
                     * Högt smalt fönster (tydligt högre än brett): heightRel = 0.55–0.70
                     * Normalt fönster: heightRel = 0.38–0.45
                     * Brett liggande fönster (tydligt bredare än högt): heightRel = 0.25–0.35
                     * Golv-till-tak-parti: heightRel = 0.85–0.95
                   Ett normalt fönster är ALDRIG under 0.25 — värden som 0.10–0.22 betyder att du
                   delat med hela fasadhöjden i stället för våningshöjden. Defaulta INTE alla
                   fönster till ≈0.40: proportionerna ska matcha bilden per fönster.
               Lista ALLA synliga fönster på framsidan med dessa värden.
               SIDOLJUS-REGEL: Fönster som sitter intill en dörr på sidorna (flankerande
               fönster, "sidoljus") är RIKTIGA fönster och ska inkluderas som separata
               fönsterposter. Räkna dem som vanliga fönster med sin xRel-position.
               Utelämna ALDRIG fönster bara för att de sitter nära en dörr.
               Notera om dörren är synlig — ange dess xRel-position.
               För den synliga SIDOFASADEN (left): använd den UPPSKALADE BESKÄRNINGEN ovan och
               räkna fönstren per våning EXAKT som de syns där.
                 - Skriv FÖRST en uppräkning i text: "Sidofasad våning 2: N fönster (beskriv vart och ett),
                   våning 1: M fönster (beskriv vart och ett), dörr: ja/nej".
                 - VIKTIGT: gavelfönster sitter ofta i PAR tätt intill varandra — titta noga och
                   kontrollera om det som ser ut som ETT brett parti i själva verket är TVÅ separata
                   fönster med en post vardera. Ett enskilt gavelfönster är sällan bredare än ~1,2 m;
                   är partiet bredare är det nästan alltid TVÅ fönster → två poster.
                 - En SIDODÖRR är INTE ett fönster — registrera aldrig en dörr som fönsterpost.
                 - Ange ENDAST fönster du faktiskt ser — hitta ALDRIG på fönster för symmetri.
                 - Om en våning på sidofasaden saknar fönster: lista inga fönster för den våningen.
                 - Sätt rätt yFloor: fönster i gavelns övre del = våning 2, nedre del = våning 1.
                 - xRel längs sidans djup (0 = bortre/bakre hörnet, 1 = främre hörnet mot framsidan).
               Baksida (back): ej synlig — lämna tom.

            5. GOLV-TILL-TAK-GLASPARTIER: Om konceptbilden visar ett glasparti som täcker mer än 70% av en
               våningshöjd, sätt heightRel ≥ 0.80. Om partiet börjar vid fasadens VÄNSTER KANT, sätt
               xRel = widthRel/2 (dvs mitt av partiet = halva bredden från kanten). Centrera ALDRIG ett
               parti som i bilden sitter mot ena kanten.
               För golv-till-tak-fönster: heightRel = 0.85–0.95. För normala fönster som täcker ca 40%
               av våningshöjden: heightRel = 0.38–0.45.

            6. Sekundära volymer: finns det lägre tillbyggda delar, vingar eller entrépartier? Beskriv deras position relativt primärvolymen.

            Ge en konkret, teknisk beskrivning med exakta xRel-värden för varje fönster. Dessa används direkt för att bygga korrekt 3D-modell.
            """
        });

        var systemMsg = """
            Du är en expert husarkitekt och 3D-analytiker. Analysera husbilder och producera en
            exakt, teknisk arkitektonisk beskrivning på svenska. Fokusera på mätbara detaljer:
            dimensioner, färger (hex), vinklar, relativa positioner. Inga generella kommentarer –
            enbart konkreta observationer från bilderna.
            """;

        // Deterministisk extraktion — samma bild ska ge samma fönsterdata.
        var payload = new Dictionary<string, object>
        {
            ["model"] = _model,
            ["max_tokens"] = 2048,
            ["system"] = systemMsg,
            ["messages"] = new[] { new { role = "user", content = contentParts } }
        };
        // OBS: temperature är borttagen fr.o.m. opus-4-7 (ger 400) och får
        // aldrig skickas ihop med top_p på claude-sonnet-4-6.
        if (AnthropicSamplingSupport.SupportsSamplingParams(_model))
            payload["temperature"] = 0;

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

        // Deterministisk geometri — samma indata ska ge samma JSON.
        var payload = new Dictionary<string, object>
        {
            ["model"] = _model,
            ["max_tokens"] = 4096,
            ["system"] = systemPrompt,
            ["messages"] = new[] { new { role = "user", content = contentParts } }
        };
        if (AnthropicSamplingSupport.SupportsSamplingParams(_model))
            payload["temperature"] = 0;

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

        var payload = new Dictionary<string, object>
        {
            ["model"] = _model,
            ["max_tokens"] = 4096,
            ["system"] = systemPrompt,
            ["messages"] = new object[]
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
        if (AnthropicSamplingSupport.SupportsSamplingParams(_model))
            payload["temperature"] = 0;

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
                // Complex footprints use extruded polygon — clear any volumes Claude may have emitted
                Volumes   = building.Footprint is "lshape" or "ushape"
                                ? []
                                : ParseAndSnapVolumes(root, building),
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
            // Always use the user-selected shapeKey — Claude must not override it.
            Footprint = shapeKey,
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
        // Pass 1: extrahera alla råa yFloor-värden för att auto-detektera basen.
        // Prompten ber om 1-baserat (1=bottenvåning), men Claude svarar ibland
        // 0-baserat (iter10). Om minsta värdet är 0 är arrayen 0-baserad och
        // värdena används direkt; annars antas 1-baserat och vi subtraherar 1.
        var rawYFloors = new List<int>();
        foreach (var w in arr.EnumerateArray())
            rawYFloors.Add(GetInt(w, "yFloor", 1));

        if (rawYFloors.Count == 0)
            return new List<Window3D>();

        var offset = rawYFloors.Min() == 0 ? 0 : 1;

        // Pass 2: bygg fönsterlistan med detekterad bas.
        var list = new List<Window3D>();
        var i = 0;
        foreach (var w in arr.EnumerateArray())
        {
            list.Add(new Window3D
            {
                XRel      = Math.Clamp(GetDouble(w, "xRel", 0.5),      0.05, 0.95),
                // Renderaren är 0-baserad. Math.Max som safety net mot negativa värden.
                YFloor    = Math.Max(0, rawYFloors[i] - offset),
                WidthRel  = Math.Clamp(GetDouble(w, "widthRel", 0.12),  0.04, 0.4),
                // 0.95 (inte 0.8) — golv-till-tak-glaspartier ska kunna nå heightRel 0.85–0.95.
                HeightRel = Math.Clamp(GetDouble(w, "heightRel", 0.4),  0.1,  0.95)
            });
            i++;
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

        // Imagen-konceptbilderna komponeras från vänster framhörn: den synliga
        // sidoväggen är husets VÄNSTRA vägg och prompten ber Claude lägga den
        // under "left". Normalisering: om Claude ändå använde gamla konventionen
        // (synlig sida under "right", left tom) flyttas datan till "left" så att
        // bildens sidofönster alltid hamnar på väggen som syns i 3D-standardvyn.
        if (!map.ContainsKey("left")
            && map.TryGetValue("right", out var rightWins))
        {
            map["left"] = rightWins;
            map.Remove("right");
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

        int? buildYear = null;
        if (m.TryGetProperty("buildYear", out var byEl) && byEl.ValueKind == JsonValueKind.Number)
        {
            var y = byEl.GetInt32();
            if (y >= 1900 && y <= 2030) buildYear = y;
        }

        return new Meta3D
        {
            Style       = GetString(m, "style", "modern"),
            Description = GetString(m, "description", ""),
            BuildYear   = buildYear,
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

    private static string BuildSystemPrompt(string shapeKey)
    {
        var isComplex = shapeKey is "lshape" or "ushape";
        var footprintValue = isComplex ? shapeKey : "rectangle";
        var footprintRule  = isComplex
            ? $"""
              - building.footprint: MÅSTE vara "{shapeKey}" — ändra INTE detta värde.
              - building.widthM/depthM: total yttre begränsningsruta för hela L-/U-formen (meter).
              - volumes: MÅSTE vara [] (tom array) — inga sekundärvolymer används för {shapeKey}.
              """
            : """
              - building.footprint: alltid "rectangle".
              - volumes: lämna [] om enkelt hus; annars beskriv anslutande sekundärvolymer (vingar).
              """;

        return $$"""
        Du är en 3D-arkitekturanalytiker. Din uppgift är att analysera bilder av ett hus
        och returnera en JSON-beskrivning av husets 3D-geometri.

        KRITISKA OUTPUT-REGLER:
        - Returnera ENBART giltig JSON. Ingen markdown, inga förklaringar, inga kommentarer.
        - Schemat måste vara EXAKT (obs: facades är platta arrayer, INTE nästlade objekt):

        {
          "building": {
            "footprint": "{{footprintValue}}",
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
            "left": [
              { "xRel": 0.45, "yFloor": 2, "widthRel": 0.12, "heightRel": 0.40 },
              { "xRel": 0.58, "yFloor": 2, "widthRel": 0.12, "heightRel": 0.40 }
            ],
            "right": []
          },
          "volumes": [],
          "door": { "wall": "front", "xRel": 0.35, "widthM": 0.95, "heightM": 2.1 },
          "patio": { "wall": "front", "widthM": 5.0, "depthM": 2.5 },
          "meta": {
            "style": "modern",
            "description": "Modern villa med sadeltak och ljus fasad",
            "buildYear": 2015
          }
        }

        FÄLTBESKRIVNINGAR:
        {{footprintRule}}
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
        ╔══════════════════════════════════════════════════════════════════════════╗
        ║  FASADDEFINITIONER – KRITISK REGEL                                     ║
        ║                                                                        ║
        ║  Konceptbilden visar huset snett framifrån, från vänster framhörn.    ║
        ║  Mappa så här:                                                         ║
        ║  "front"  = den mest synliga/exponerade fasaden i konceptbilden        ║
        ║  "left"   = den synliga SIDOFASADEN/gaveln (till VÄNSTER i bilden)     ║
        ║  "right"  = motsatt sida (EJ synlig — lämna tom)                       ║
        ║  "back"   = baksidan (EJ synlig — lämna tom)                           ║
        ╚══════════════════════════════════════════════════════════════════════════╝

        - facades: PLATTA arrayer av fönsterobjekt per fasad (front/back/left/right)
        - window.xRel: horisontell center 0..1 (0=vänster kant, 1=höger kant av DENNA fasad)
        - window.yFloor: våning (1=bottenvåning, 2=övervåning)
        - window.widthRel: fönsterbredd som andel av fasadbredden (0.04..0.4)
        - window.heightRel: fönsterhöjd som andel av EN VÅNINGS höjd (0.1..0.95) —
          ALDRIG som andel av hela fasadens höjd. Proportionsklasser efter fönstrets
          form i bilden (defaulta INTE alla till ≈0.40):
            * Högt smalt fönster: heightRel = 0.55–0.70
            * Normalt fönster: heightRel = 0.38–0.45
            * Brett liggande fönster: heightRel = 0.25–0.35
            * Golv-till-tak-parti: heightRel = 0.85–0.95
          Ett normalt fönster är ALDRIG under 0.25.

        FÖNSTERPLACERING – exakt läsning av konceptbilden:
        STEG 1 – Räkna fönster på framsidan (front):
          Identifiera varje fönster per våning. För varje fönster:
          - Uppskatta xRel: fönstrets horisontella mittläge som bråkdel av fasadbredden.
            Exempel: fönster längst till vänster på en 12 m bred fasad → xRel ≈ 0.15
            Centrerat fönster → xRel = 0.50, längst höger → xRel ≈ 0.85
          - Dörrens utrymme: om dörr är till vänster (xRel≈0.35), placera inte ett fönster
            på samma position. Flankerande fönster har xRel ≈ 0.15 och 0.75.
          - OBS om entréfönster: Fönster som sitter direkt bredvid ytterdörren ("flankerande
            fönster" / "sidoljus") är RIKTIGA fönster och ska alltid räknas med.
            Exempel: dörr xRel=0.50, fönster till vänster xRel≈0.36, fönster till höger
            xRel≈0.64 — BÅDA ska finnas med i front-arrayen.
        STEG 2 – Synlig sidofasad/gavel ("left"):
          Räkna sidofasadens fönster per våning EXAKT som i bilden — rätt antal per våning
          är viktigare än perfekt position. Om analysbeskrivningen anger N fönster på en
          våning ska JSON innehålla EXAKT N poster för den våningen.
          Gavelfönster sitter ofta i PAR — två tätt placerade fönster är TVÅ poster, inte en.
          Ange xRel längs SIDANS djup (0 = bakre hörnet, 1 = främre hörnet mot framsidan).
          Hitta ALDRIG på fönster som inte syns. Våning utan fönster → inga poster.
          Har sidofasaden en dörr i stället för fönster på bottenvåningen → lämna
          bottenvåningen tom. Endast om sidan är HELT skymd: 2 fönster per våning
          (xRel 0.33 och 0.67). Ej synlig motsatt sida (right): lämna tom.
        STEG 3 – Baksidan (back):
          Baksidan syns INTE i konceptbilden. Lämna "back": [] — renderaren speglar
          framsidans fönster automatiskt.

        Fönsterstorlekar:
        - Smalt fönster: widthRel≈0.08, heightRel≈0.40
        - Normalt fönster: widthRel≈0.14, heightRel≈0.42
        - Högt smalt fönster: widthRel≈0.08, heightRel≈0.55–0.70
        - Brett liggande fönster: widthRel≈0.18–0.28, heightRel≈0.25–0.35
        - Brett/panorama: widthRel≈0.22–0.32, heightRel≈0.45
        - Franska dörr/högt: widthRel≈0.10, heightRel≈0.65
        - Golv-till-tak-parti vänster kant: widthRel≈0.35, heightRel≈0.88, xRel=widthRel/2≈0.175
        - Golv-till-tak-parti höger kant: widthRel≈0.30, heightRel≈0.88, xRel=1-widthRel/2≈0.85

        - door: OBLIGATORISKT – placera ytterdörren exakt där den syns i bilden.
          wall: "front" (normalt), xRel: horisontell center 0..1.
          widthM: 0.9–1.2. heightM: 2.0–2.2.
          Om dörr syns i mitten → xRel=0.50. Till vänster av mitten → xRel≈0.30–0.40.
          Om ingen ytterdörr är synlig: placera en rimlig dörr med xRel=0.50.
        - patio: uteplatts-/terrassplatta utanför ytterdörren (null om ingen terrass syns).
          wall: samma fasad som dörren. widthM: plattans bredd längs fasaden. depthM: djup ut från huset.
        - meta.style: arkitektonisk stil ("modern", "scandi", "classic" etc.)
        - meta.description: kort beskrivning av huset på svenska (en mening)
        - meta.buildYear: uppskattat byggår baserat på arkitektonisk stil och detaljer (heltal 1900–2030).
          Ledtrådar: platt tak + stora fönster → ofta 1960–1985 eller 2005+; sadeltak + träpanel → 1950–2000;
          klassisk villa → 1910–1960; minimalistisk betong → 2010+. Anpassa efter fasadmaterial och takform.

        Analysera bilderna noggrant och följ analysen i instruktionerna. Returnera nu ENBART JSON.
        """;
    }

    private static string BuildUserText(string shapeKey, int floors, string architectureDescription)
    {
        var footprintNote = shapeKey is "lshape" or "ushape"
            ? $"\n5. building.footprint MÅSTE vara \"{shapeKey}\" och volumes MÅSTE vara []. " +
              $"Ange widthM/depthM som total yttre begränsningsruta för hela {shapeKey}-formen."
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
        4. Placera fönster enligt de relativa positioner som beskrivs i analysen{footprintNote}

        Returnera ENBART JSON enligt schemat.
        """;
    }
}
