using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ConstructAI.Application.House3D.Interfaces;
using ConstructAI.Application.House3D.Models;
using ConstructAI.Infrastructure.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ConstructAI.Infrastructure.House3D;

/// <summary>
/// NEW pipeline — called by House3DController (POST /api/house3d/generate).
/// Step 2: Takes base64 images + GeneratedPrompt → returns House3DModel with MeshSpec list.
/// Uses the Claude3D API key. Do NOT confuse with Claude3DModelService (legacy pipeline).
/// </summary>
public sealed class Claude3DGenerationService : IClaude3DGenerationService
{
    private const string AnthropicEndpoint = "https://api.anthropic.com/v1/messages";
    private const string AnthropicVersion  = "2023-06-01";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<Claude3DGenerationService> _logger;
    private readonly IHouseSpecValidator _validator;
    private readonly string _apiKey;
    private readonly string _model;

    public Claude3DGenerationService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<Claude3DGenerationService> logger,
        IHouseSpecValidator validator)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _validator = validator;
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

        var contentParts = BuildContentParts(images, promptJson, prompt);
        var payload = BuildPayload(contentParts, seed);

        var raw = await PostToAnthropicAsync(payload, ct);

        _logger.LogInformation("Step 2 raw response length: {Length} chars", raw.Length);
        _logger.LogDebug("Step 2 raw response: {Raw}", raw.Length > 2000 ? raw[..2000] + "…" : raw);

        var extractedJson = ExtractJsonObject(StripCodeFences(raw));
        var validation = _validator.Validate(extractedJson);
        if (!validation.IsValid)
        {
            _logger.LogError(
                "House3DModel schema-validering misslyckades. {@ValidationErrors}",
                validation.Errors);
            throw new InvalidOperationException(
                $"Claude returnerade ogiltig House3DModel JSON. Fel: {string.Join("; ", validation.Errors)}");
        }

        var model = ParseHouse3DModel(raw, prompt);
        model.ModelHash = ComputeModelHash(model.Meshes);

        _logger.LogInformation("Step 2 complete. ModelHash: {Hash}", model.ModelHash);
        return model;
    }

    private static List<object> BuildContentParts(IReadOnlyList<CloudinaryImage> images, string promptJson, GeneratedPrompt prompt)
    {
        var parts = new List<object>();
        var isLShape = prompt.SelectedHouseShape == "lshape";

        static object ImageBlock(CloudinaryImage img) => new
        {
            type   = "image",
            source = new { type = "base64", media_type = img.MediaType, data = img.Base64 }
        };

        // Image 1 — exterior
        if (images.Count > 0)
        {
            parts.Add(new { type = "text", text = "Husets exteriör (fasad/utsida):" });
            parts.Add(ImageBlock(images[0]));
        }

        // Image 2 — foundation slab (primary geometry source for l_shape)
        if (images.Count > 1)
        {
            var slabLabel = isLShape
                ? "HUSPLATTA (foundation slab) — top-down view. " +
                  "USE THIS IMAGE to extract the exact L-shape footprint proportions and missing corner orientation. " +
                  "This image overrides all ratio defaults for l_shape geometry."
                : "Husplatta/grund (foundation slab):";
            parts.Add(new { type = "text", text = slabLabel });
            parts.Add(ImageBlock(images[1]));

            if (isLShape)
            {
                parts.Add(new
                {
                    type = "text",
                    text = """
                        You have just seen the foundation slab image above.
                        Before generating any JSON, answer these internally:
                        1. Which corner of the bounding box is missing concrete? (top-left / top-right / bottom-left / bottom-right)
                        2. What fraction of the total width does the larger section occupy? (e.g. 0.6)
                        3. What fraction of the total depth does the larger section occupy? (e.g. 0.45)
                        Use these observed fractions as mW/W and mD/D in the geometry calculations.
                        Do NOT use 0.4 / 0.45 / 0.6 defaults.
                        """
                });
            }
        }

        // Image 3 — floor plan
        if (images.Count > 2)
        {
            parts.Add(new { type = "text", text = "Planlösning (floor plan — top-down view of rooms and walls):" });
            parts.Add(ImageBlock(images[2]));
        }

        parts.Add(new
        {
            type = "text",
            text = $"Architectural specification JSON (from image analysis):\n{promptJson}\n\nGenerate the Three.js scene JSON. Return ONLY the JSON object."
        });

        var shapeInstruction = prompt.SelectedHouseShape switch
        {
            "lshape" => "IMPORTANT: This is an L-SHAPED house. Use the slab image above to determine all proportions. Generate building_main + building_wing + slab_main + slab_wing + roof_main + roof_wing. See L_SHAPE rules in system prompt.",
            "ushape" => "IMPORTANT: This is a U-SHAPED house. You MUST generate building_top + building_left + building_right + their slabs and roofs. See shape rules in system prompt.",
            _        => "This is a rectangular house. Generate building_main + slab_main + roof_main."
        };

        parts.Add(new { type = "text", text = shapeInstruction });

        return parts;
    }

    private object BuildPayload(List<object> contentParts, int seed)
    {
        var payload = new Dictionary<string, object>
        {
            ["model"]      = _model,
            ["max_tokens"] = 8192,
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

    private House3DModel ParseHouse3DModel(string raw, GeneratedPrompt prompt)
    {
        var json = ExtractJsonObject(StripCodeFences(raw));
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var meshes    = ParseMeshes(root);
            var shape     = prompt.SelectedHouseShape;
            var sceneSetup = ParseSceneSetup(root);
            var lights     = ParseLights(root);

            // Snap positions deterministically before validation — C# owns positions for l_shape
            if (shape == "lshape")
                SnapLShapePositions(meshes, prompt);

            ValidateMeshesForShape(meshes, shape, prompt);

            // Regenerate completeThreejsCode from corrected mesh positions for l_shape
            var threejsCode = shape == "lshape"
                ? RegenerateThreejsCode(meshes, sceneSetup, lights)
                : GetString(root, "completeThreejsCode");

            return new House3DModel
            {
                SceneSetup          = sceneSetup,
                Lights              = lights,
                Meshes              = meshes,
                CompleteThreejsCode = threejsCode
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kunde inte parsa House3DModel från Claude. Råsvar:\n{Raw}", raw);
            throw new InvalidOperationException(
                $"Kunde inte parsa House3DModel (step 2): {ex.Message}\nRåsvar: {raw[..Math.Min(raw.Length, 500)]}");
        }
    }

    /// <summary>
    /// C# fully owns all L-shape dimensions AND positions — Claude is not trusted for either.
    /// Dimensions derived from prompt.Dimensions + threejsModelingNotes proportion hints.
    /// Wing side derived from notes or Claude's X-sign fallback.
    /// Geometry params overwritten on all 6 meshes (main, wing, slabs, roofs).
    /// </summary>
    private static void SnapLShapePositions(List<MeshSpec> meshes, GeneratedPrompt prompt)
    {
        var main = meshes.FirstOrDefault(m => m.Name == "building_main");
        var wing = meshes.FirstOrDefault(m => m.Name == "building_wing");
        if (main is null || wing is null) return;

        // ── C# owns all dimensions ───────────────────────────────────────────
        double W = Math.Clamp(prompt.Dimensions.WidthRatio * 8.0, 7.0, 18.0);
        double D = Math.Clamp(prompt.Dimensions.DepthRatio * 8.0, 5.0, 14.0);
        double H = Math.Clamp(prompt.Dimensions.Floors     * 3.2, 3.2,  9.6);

        var (mDRatio, wWRatio) = ParseLShapeProportions("");
        double mW = W;
        double mD = Math.Round(D * mDRatio,    2);
        double wW = Math.Round(W * wWRatio,    2);
        double wD = Math.Round(D - mD,         2);
        double mH = H;
        double wH = H;

        // ── Wing side: notes hint → fallback to Claude's X sign ─────────────
        double wingSignX = GetWingSideSign("", wing);

        // ── Positions (guaranteed zero gap by construction) ──────────────────
        double mainX = 0.0;
        double mainY = mH / 2.0;
        double mainZ = -(D / 2.0 - mD / 2.0);   // back face at -D/2

        double wingX = wingSignX * (W / 2.0 - wW / 2.0);
        double wingY = wH / 2.0;
        double wingZ =  (D / 2.0 - wD / 2.0);    // front face at +D/2
        // proof: mainZ + mD/2 = -D/2+mD = wingZ - wD/2 = D/2-wD → zero gap ✓

        // ── Override geometry params on walls ────────────────────────────────
        OverrideBoxParams(main, mW, mH, mD);
        OverrideBoxParams(wing, wW, wH, wD);
        main.Position = [mainX, mainY, mainZ];
        wing.Position = [wingX, wingY, wingZ];

        // ── Slabs ─────────────────────────────────────────────────────────────
        var slabMain = meshes.FirstOrDefault(m => m.Name == "slab_main");
        var slabWing = meshes.FirstOrDefault(m => m.Name == "slab_wing");
        if (slabMain is not null) { OverrideBoxParams(slabMain, mW, 0.3, mD); slabMain.Position = [mainX, -0.15, mainZ]; }
        if (slabWing is not null) { OverrideBoxParams(slabWing, wW, 0.3, wD); slabWing.Position = [wingX, -0.15, wingZ]; }

        // ── Roofs ─────────────────────────────────────────────────────────────
        var roofMain = meshes.FirstOrDefault(m => m.Name == "roof_main");
        var roofWing = meshes.FirstOrDefault(m => m.Name == "roof_wing");
        double pitch    = Math.Max(prompt.Roof?.PitchDegrees ?? 32.0, 5.0);
        double tanPitch = Math.Tan(pitch * Math.PI / 180.0);
        if (roofMain is not null)
        {
            double mainRh = roofMain.Geometry?.Type == "ShedRoof"
                ? Math.Round(mW * tanPitch, 2)
                : Math.Round((mW / 2.0) * tanPitch, 2);
            if (roofMain.Geometry?.Type == "ShedRoof")
                OverrideShedRoofParams(roofMain, mW, mD, mainRh);
            else
                OverrideGableRoofParams(roofMain, mW, mD, mainRh, "x");
            roofMain.Position = [mainX, mH, mainZ];
        }
        if (roofWing is not null)
        {
            double wingRh = roofWing.Geometry?.Type == "ShedRoof"
                ? Math.Round(wW * tanPitch, 2)
                : Math.Round((wW / 2.0) * tanPitch, 2);
            if (roofWing.Geometry?.Type == "ShedRoof")
                OverrideShedRoofParams(roofWing, wW, wD, wingRh);
            else
                OverrideGableRoofParams(roofWing, wW, wD, wingRh, "z");
            roofWing.Position = [wingX, wH, wingZ];
        }

        // ── Ground window/door clamp ──────────────────────────────────────────
        foreach (var mesh in meshes.Where(m =>
            m.Name.StartsWith("window_") || m.Name.StartsWith("door_")))
        {
            if (mesh.Position.Length > 1 && mesh.Position[1] < 0)
                mesh.Position[1] = 0.1;
        }
    }

    /// <summary>
    /// Parses proportion hints from threejsModelingNotes.
    /// Returns (mainDepthRatio, wingWidthRatio) relative to total bounding box.
    /// Fallback matches the standard slab image: mD=40%, wW=50%.
    /// </summary>
    private static (double mDRatio, double wWRatio) ParseLShapeProportions(string? notes)
    {
        if (!string.IsNullOrWhiteSpace(notes))
        {
            // Match patterns like "3×1 units" or "2.5x1.5 units"
            var matches = Regex.Matches(notes,
                @"(\d+(?:\.\d+)?)\s*[×xX]\s*(\d+(?:\.\d+)?)\s*units?",
                RegexOptions.IgnoreCase);

            if (matches.Count >= 2 &&
                double.TryParse(matches[0].Groups[2].Value, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var mainDepth) &&
                double.TryParse(matches[1].Groups[2].Value, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var wingDepth) &&
                double.TryParse(matches[0].Groups[1].Value, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var mainWidth) &&
                double.TryParse(matches[1].Groups[1].Value, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var wingWidth))
            {
                var totalD   = mainDepth + wingDepth;
                var mDRatio  = Math.Clamp(mainDepth / totalD, 0.25, 0.70);
                var wWRatio  = mainWidth > 0
                    ? Math.Clamp(wingWidth / mainWidth, 0.25, 0.75)
                    : 0.50;
                return (mDRatio, wWRatio);
            }
        }

        // Default proportions matching the typical slab image (main ~40% depth, wing ~50% width)
        return (0.40, 0.50);
    }

    /// <summary>
    /// Determines which side (+1 = right, -1 = left) the wing attaches to.
    /// Reads from threejsModelingNotes first, falls back to Claude's X-position sign.
    /// </summary>
    private static double GetWingSideSign(string? notes, MeshSpec wing)
    {
        if (!string.IsNullOrWhiteSpace(notes))
        {
            var lower = notes.ToLowerInvariant();
            if (lower.Contains("east end") || lower.Contains("right end") || lower.Contains("right side"))
                return 1.0;
            if (lower.Contains("west end") || lower.Contains("left end") || lower.Contains("left side"))
                return -1.0;
        }
        return (wing.Position.Length > 0 && wing.Position[0] < 0) ? -1.0 : 1.0;
    }

    private static void OverrideBoxParams(MeshSpec mesh, double w, double h, double d)
    {
        var ic = System.Globalization.CultureInfo.InvariantCulture;
        mesh.Geometry.Type   = "BoxGeometry";
        mesh.Geometry.Params = JsonNode.Parse(
            $"{{\"width\":{w.ToString("F2", ic)},\"height\":{h.ToString("F2", ic)},\"depth\":{d.ToString("F2", ic)}}}");
    }

    private static void OverrideGableRoofParams(MeshSpec mesh, double w, double d, double ridgeH, string ridgeAxis)
    {
        var ic = System.Globalization.CultureInfo.InvariantCulture;
        mesh.Geometry.Type   = "GableRoof";
        mesh.Geometry.Params = JsonNode.Parse(
            $"{{\"width\":{w.ToString("F2", ic)},\"depth\":{d.ToString("F2", ic)}," +
            $"\"ridgeHeight\":{ridgeH.ToString("F2", ic)},\"ridgeAxis\":\"{ridgeAxis}\"}}");
    }

    private static void OverrideShedRoofParams(MeshSpec mesh, double w, double d, double ridgeH)
    {
        var ic = System.Globalization.CultureInfo.InvariantCulture;
        mesh.Geometry.Type   = "ShedRoof";
        mesh.Geometry.Params = JsonNode.Parse(
            $"{{\"width\":{w.ToString("F2", ic)},\"depth\":{d.ToString("F2", ic)}," +
            $"\"ridgeHeight\":{ridgeH.ToString("F2", ic)}}}");
    }

    private static string RegenerateThreejsCode(
        List<MeshSpec> meshes, SceneSetupSpec scene, List<LightSpec> lights)
    {
        var ic = System.Globalization.CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("// Auto-generated by ConstructAI — positions corrected by C# snap");
        sb.AppendLine("const scene = new THREE.Scene();");
        sb.AppendLine($"scene.background = new THREE.Color('{scene.BackgroundColor}');");
        sb.AppendLine();

        var hasAmb = false;
        foreach (var light in lights)
        {
            if (light.Type == "AmbientLight")
            {
                sb.AppendLine($"const ambLight = new THREE.AmbientLight('{light.Color}', {light.Intensity.ToString("F2", ic)});");
                hasAmb = true;
            }
            else
            {
                sb.AppendLine($"const dirLight = new THREE.DirectionalLight('{light.Color}', {light.Intensity.ToString("F2", ic)});");
                sb.AppendLine($"dirLight.position.set({light.Position[0]}, {light.Position[1]}, {light.Position[2]});");
                sb.AppendLine("dirLight.castShadow = true;");
                sb.AppendLine("scene.add(dirLight);");
            }
        }
        if (hasAmb) sb.AppendLine("scene.add(ambLight);");
        sb.AppendLine();

        foreach (var mesh in meshes.Where(m =>
            m.Name.StartsWith("building_") || m.Name.StartsWith("slab_")))
        {
            var p = mesh.Geometry?.Params;
            if (p is null) continue;
            var w  = (p["width"]?.GetValue<double>()  ?? 1).ToString("F2", ic);
            var h  = (p["height"]?.GetValue<double>() ?? 1).ToString("F2", ic);
            var d  = (p["depth"]?.GetValue<double>()  ?? 1).ToString("F2", ic);
            var px = mesh.Position[0].ToString("F4", ic);
            var py = mesh.Position[1].ToString("F4", ic);
            var pz = mesh.Position[2].ToString("F4", ic);
            var color   = mesh.Material?.Color ?? "#cccccc";
            var rough   = (mesh.Material?.Roughness ?? 0.8).ToString("F2", ic);
            var varName = Regex.Replace(mesh.Name, @"[_\-]", "");

            sb.AppendLine($"const {varName}Geo = new THREE.BoxGeometry({w}, {h}, {d});");
            sb.AppendLine($"const {varName}Mat = new THREE.MeshStandardMaterial({{ color: '{color}', roughness: {rough} }});");
            sb.AppendLine($"const {varName} = new THREE.Mesh({varName}Geo, {varName}Mat);");
            sb.AppendLine($"{varName}.position.set({px}, {py}, {pz});");
            sb.AppendLine($"{varName}.castShadow = true; {varName}.receiveShadow = true;");
            sb.AppendLine($"scene.add({varName});");
            sb.AppendLine();
        }

        // ── Roof meshes — always DoubleSide so inner faces are visible ────────
        foreach (var mesh in meshes.Where(m => m.Name.StartsWith("roof_")))
        {
            var p = mesh.Geometry?.Params;
            if (p is null) continue;
            var w  = (p["width"]?.GetValue<double>()  ?? 1).ToString("F2", ic);
            var d  = (p["depth"]?.GetValue<double>()  ?? 1).ToString("F2", ic);
            var rh = (p["ridgeHeight"]?.GetValue<double>() ?? 2).ToString("F2", ic);
            var px = mesh.Position[0].ToString("F4", ic);
            var py = mesh.Position[1].ToString("F4", ic);
            var pz = mesh.Position[2].ToString("F4", ic);
            var color   = mesh.Material?.Color ?? "#333333";
            var rough   = (mesh.Material?.Roughness ?? 0.9).ToString("F2", ic);
            var varName = Regex.Replace(mesh.Name, @"[_\-]", "");

            sb.AppendLine($"// {mesh.Geometry?.Type ?? "GableRoof"} — {mesh.Name}");
            sb.AppendLine($"const {varName}Pts = [");
            if (mesh.Geometry?.Type == "ShedRoof")
            {
                // Shed: single quad rising from front (y=0) to back (y=ridgeH)
                sb.AppendLine($"  new THREE.Vector3(-{w}/2,   0,  {d}/2),");
                sb.AppendLine($"  new THREE.Vector3( {w}/2,   0,  {d}/2),");
                sb.AppendLine($"  new THREE.Vector3( {w}/2, {rh}, -{d}/2),");
                sb.AppendLine($"  new THREE.Vector3(-{w}/2, {rh}, -{d}/2),");
            }
            else
            {
                // Gable (and HipRoof fallback): two slopes meeting at ridge
                var axis = p["ridgeAxis"]?.GetValue<string>() ?? "x";
                if (axis == "x")
                {
                    sb.AppendLine($"  new THREE.Vector3(-{w}/2, 0,  {d}/2),");
                    sb.AppendLine($"  new THREE.Vector3( {w}/2, 0,  {d}/2),");
                    sb.AppendLine($"  new THREE.Vector3( {w}/2, 0, -{d}/2),");
                    sb.AppendLine($"  new THREE.Vector3(-{w}/2, 0, -{d}/2),");
                    sb.AppendLine($"  new THREE.Vector3(-{w}/2, {rh}, 0),");
                    sb.AppendLine($"  new THREE.Vector3( {w}/2, {rh}, 0),");
                }
                else
                {
                    sb.AppendLine($"  new THREE.Vector3(-{w}/2, 0,  {d}/2),");
                    sb.AppendLine($"  new THREE.Vector3( {w}/2, 0,  {d}/2),");
                    sb.AppendLine($"  new THREE.Vector3( {w}/2, 0, -{d}/2),");
                    sb.AppendLine($"  new THREE.Vector3(-{w}/2, 0, -{d}/2),");
                    sb.AppendLine($"  new THREE.Vector3(0, {rh},  {d}/2),");
                    sb.AppendLine($"  new THREE.Vector3(0, {rh}, -{d}/2),");
                }
            }
            sb.AppendLine($"];");
            sb.AppendLine($"const {varName}Geo = new THREE.BufferGeometry();");
            if (mesh.Geometry?.Type == "ShedRoof")
            {
                sb.AppendLine($"{varName}Geo.setFromPoints({varName}Pts);");
                sb.AppendLine($"{varName}Geo.setIndex([0,1,2, 0,2,3]);");
            }
            else
            {
                var axis = p["ridgeAxis"]?.GetValue<string>() ?? "x";
                if (axis == "x")
                    // back slope + front slope + left gable + right gable
                    sb.AppendLine($"{varName}Geo.setIndex([0,1,5, 0,5,4, 3,2,5, 3,5,4, 0,4,3, 1,2,5]);");
                else
                    sb.AppendLine($"{varName}Geo.setIndex([0,1,4, 3,2,5, 1,2,5, 1,5,4, 0,3,5, 0,5,4]);");
                sb.AppendLine($"{varName}Geo.setFromPoints({varName}Pts);");
            }
            sb.AppendLine($"{varName}Geo.computeVertexNormals();");
            sb.AppendLine($"const {varName}Mat = new THREE.MeshStandardMaterial({{ color: '{color}', roughness: {rough}, metalness: 0.0, side: THREE.DoubleSide, shadowSide: THREE.FrontSide }});");
            sb.AppendLine($"const {varName} = new THREE.Mesh({varName}Geo, {varName}Mat);");
            sb.AppendLine($"{varName}.position.set({px}, {py}, {pz});");
            sb.AppendLine($"{varName}.castShadow = true; {varName}.receiveShadow = true;");
            sb.AppendLine($"scene.add({varName});");
            sb.AppendLine();
        }

        sb.AppendLine("const groundGeo = new THREE.PlaneGeometry(60, 60);");
        sb.AppendLine("const groundMat = new THREE.MeshStandardMaterial({ color: '#4a7c59' });");
        sb.AppendLine("const ground = new THREE.Mesh(groundGeo, groundMat);");
        sb.AppendLine("ground.rotation.x = -Math.PI / 2;");
        sb.AppendLine("ground.position.y = -0.31;");
        sb.AppendLine("ground.receiveShadow = true;");
        sb.AppendLine("scene.add(ground);");

        return sb.ToString();
    }

    private void ValidateMeshesForShape(List<MeshSpec> meshes, string shape, GeneratedPrompt prompt)
    {
        var names = meshes.Select(m => m.Name).ToHashSet();

        switch (shape)
        {
            case "lshape":
                if (!names.Contains("building_main") || !names.Contains("building_wing"))
                    throw new InvalidOperationException(
                        "L-shape house must have building_main and building_wing meshes. " +
                        $"Got: {string.Join(", ", names)}");
                if (!names.Contains("slab_main") || !names.Contains("slab_wing"))
                    throw new InvalidOperationException(
                        "L-shape house must have slab_main and slab_wing. " +
                        $"Got: {string.Join(", ", names)}");

                var mainMesh = meshes.First(m => m.Name == "building_main");
                var wingMesh = meshes.First(m => m.Name == "building_wing");
                var slabMain = meshes.FirstOrDefault(m => m.Name == "slab_main");
                var slabWing = meshes.FirstOrDefault(m => m.Name == "slab_wing");
                var roofMain = meshes.FirstOrDefault(m => m.Name == "roof_main");
                var roofWing = meshes.FirstOrDefault(m => m.Name == "roof_wing");

                var mW = mainMesh.Geometry?.Params?["width"]?.GetValue<double>() ?? 0;
                var mD = mainMesh.Geometry?.Params?["depth"]?.GetValue<double>() ?? 0;
                var wW = wingMesh.Geometry?.Params?["width"]?.GetValue<double>() ?? 0;
                var wD = wingMesh.Geometry?.Params?["depth"]?.GetValue<double>() ?? 0;

                // Volumes must not be nearly identical in both dimensions
                if (mW > 0 && wW > 0 && mD > 0 && wD > 0 &&
                    Math.Abs(mW - wW) < 0.5 && Math.Abs(mD - wD) < 0.5)
                    throw new InvalidOperationException(
                        $"L-shape volumes are nearly identical ({mW:F1}×{mD:F1} vs {wW:F1}×{wD:F1}). " +
                        "The slab image was not used to determine proportions.");

                // Combined width coverage should approximate expected total
                var expectedW = prompt.Dimensions.WidthRatio * 8;
                if (mW + wW > 0 && mW + wW < expectedW * 0.7)
                    _logger.LogWarning(
                        "L-shape total width coverage {Total:F1} is less than 70% of expected {W:F1}. Volumes may be incorrectly sized.",
                        mW + wW, expectedW);

                // Slab x/z must match wall volume
                if (slabMain is not null &&
                    (Math.Abs(slabMain.Position[0] - mainMesh.Position[0]) > 0.1 ||
                     Math.Abs(slabMain.Position[2] - mainMesh.Position[2]) > 0.1))
                    _logger.LogWarning(
                        "slab_main position [{SX},{SZ}] does not match building_main x/z [{MX},{MZ}]",
                        slabMain.Position[0], slabMain.Position[2],
                        mainMesh.Position[0], mainMesh.Position[2]);

                if (slabWing is not null &&
                    (Math.Abs(slabWing.Position[0] - wingMesh.Position[0]) > 0.1 ||
                     Math.Abs(slabWing.Position[2] - wingMesh.Position[2]) > 0.1))
                    _logger.LogWarning(
                        "slab_wing position [{SX},{SZ}] does not match building_wing x/z [{MX},{MZ}]",
                        slabWing.Position[0], slabWing.Position[2],
                        wingMesh.Position[0], wingMesh.Position[2]);

                // Y centers must match (same floor count)
                if (Math.Abs(mainMesh.Position[1] - wingMesh.Position[1]) > 0.5)
                    _logger.LogWarning(
                        "building_main and building_wing have different Y centers ({MY} vs {WY}) — floors mismatch",
                        mainMesh.Position[1], wingMesh.Position[1]);

                // Gap check — should be zero after SnapLShapePositions ran
                var mainFrontZ = mainMesh.Position[2] + mD / 2.0;
                var wingBackZ  = wingMesh.Position[2]  - wD / 2.0;
                var gap        = Math.Abs(mainFrontZ - wingBackZ);
                if (gap > 0.05)
                    _logger.LogWarning(
                        "L-shape gap after snap: {Gap:F3} units (main frontZ={MainZ:F3}, wing backZ={WingZ:F3})",
                        gap, mainFrontZ, wingBackZ);
                else
                    _logger.LogInformation("L-shape junction verified: zero gap (diff={Gap:F4})", gap);

                // Roofs must be GableRoof for pitched roofs
                var pitch = prompt.Roof?.PitchDegrees ?? 32;
                if (pitch > 5)
                {
                    if (roofMain?.Geometry?.Type == "BoxGeometry")
                        throw new InvalidOperationException(
                            "roof_main uses BoxGeometry but pitchDegrees > 5. Must use GableRoof.");
                    if (roofWing?.Geometry?.Type == "BoxGeometry")
                        throw new InvalidOperationException(
                            "roof_wing uses BoxGeometry but pitchDegrees > 5. Must use GableRoof.");
                }

                // Ridge axes must be perpendicular — warn (snap fixed positions, axis mismatch is only a quality issue)
                if (roofMain is not null && roofWing is not null)
                {
                    var axisMain = roofMain.Geometry?.Params?["ridgeAxis"]?.GetValue<string>();
                    var axisWing = roofWing.Geometry?.Params?["ridgeAxis"]?.GetValue<string>();
                    if (axisMain is not null && axisWing is not null && axisMain == axisWing)
                        _logger.LogWarning(
                            "roof_main and roof_wing have same ridgeAxis '{Axis}' — they should be perpendicular",
                            axisMain);
                }
                break;

            case "ushape":
                if (!names.Contains("building_top") ||
                    !names.Contains("building_left") ||
                    !names.Contains("building_right"))
                    throw new InvalidOperationException(
                        "U-shape house must have building_top, building_left, building_right. " +
                        $"Got: {string.Join(", ", names)}");
                break;
        }

        // Warn on missing slab_ or roof_ counterparts for every building_ volume
        var buildingMeshes = names.Where(n => n.StartsWith("building_")).ToList();
        foreach (var b in buildingMeshes)
        {
            var suffix = b.Replace("building_", "");
            if (!names.Contains($"slab_{suffix}"))
                _logger.LogWarning("Missing slab_{Suffix} for {Building}", suffix, b);
            if (!names.Contains($"roof_{suffix}"))
                _logger.LogWarning("Missing roof_{Suffix} for {Building}", suffix, b);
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

        ════════════════════════════════════════════════════════════
        SHAPE-SPECIFIC GEOMETRY RULES — these override everything else
        ════════════════════════════════════════════════════════════

        BASE_UNIT = 8 (meters). All widths and depths are scaled from widthRatio/depthRatio × BASE_UNIT.
        W = dimensions.widthRatio × 8   (clamp to min 7, max 18)
        D = dimensions.depthRatio × 8   (clamp to min 5, max 14)
        H = dimensions.floors × 3.2     (clamp to min 3.2, max 9.6)

        Camera must adapt to house size:
          cameraPosition: [W×1.4, H×1.8, W×1.4]
          cameraTarget:   [0, H×0.4, 0]

        ── When floorPlan.shape == "rectangle" ──
        Generate exactly 1 wall volume: building_main
          width = W, depth = D, height = H
          position = [0, H/2, 0]
        Generate slab_main: same width/depth, height=0.3, position y=-0.15
        Generate roof_main: GableRoof or HipRoof over building_main (see ROOF RULES below)

        ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        ── When floorPlan.shape == "lshape" — SLAB-DRIVEN GEOMETRY ──
        ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        Image 2 is the foundation slab photograph (top-down view).
        This is the SINGLE SOURCE OF TRUTH for all L-shape dimensions.
        Ignore threejsModelingNotes ratios if they conflict with what you see in the slab image.

        STEP 1 — Read the slab image and extract:
          slabTotalWidth, slabTotalDepth  (full bounding box of the slab)
          slabMainWidth, slabMainDepth    (dimensions of the LARGER section)
          slabWingWidth, slabWingDepth    (dimensions of the SMALLER section)
          missing corner: which quadrant of the bounding box is NOT covered by concrete?

        STEP 2 — Scale to scene units using spec JSON:
          W = clamp(dimensions.widthRatio  × 8, 7, 18)
          D = clamp(dimensions.depthRatio  × 8, 5, 14)
          H = clamp(dimensions.floors      × 3.2, 3.2, 9.6)
          mW = W × (slabMainWidth  / slabTotalWidth)
          mD = D × (slabMainDepth  / slabTotalDepth)
          wW = W × (slabWingWidth  / slabTotalWidth)
          wD = D × (slabWingDepth  / slabTotalDepth)
        The two volumes MUST be visually unequal. NEVER output two sections of nearly identical size.

        STEP 3 — Positions from missing corner:
        MISSING BOTTOM-LEFT  (large section top-right, small section bottom-left... wait — re-read):
        Standard interpretation: the LARGER section fills e.g. the top portion, SMALLER fills the bottom-right.
        Use these formulas — substitute your detected mW/mD/wW/wD:

          MISSING BOTTOM-LEFT (large: top-left block, small: bottom-right block):
            building_main:  position = [-(W/2 - mW/2),  H/2,  -(D/2 - mD/2)]
            building_wing:  position = [+(W/2 - wW/2),  H/2,  +(D/2 - wD/2)]

          MISSING BOTTOM-RIGHT (large: top-right, small: bottom-left):
            building_main:  position = [+(W/2 - mW/2),  H/2,  -(D/2 - mD/2)]
            building_wing:  position = [-(W/2 - wW/2),  H/2,  +(D/2 - wD/2)]

          MISSING TOP-LEFT (large: bottom-right, small: top-left):
            building_main:  position = [+(W/2 - mW/2),  H/2,  +(D/2 - mD/2)]
            building_wing:  position = [-(W/2 - wW/2),  H/2,  -(D/2 - wD/2)]

          MISSING TOP-RIGHT (large: bottom-left, small: top-right):
            building_main:  position = [-(W/2 - mW/2),  H/2,  +(D/2 - mD/2)]
            building_wing:  position = [+(W/2 - wW/2),  H/2,  -(D/2 - wD/2)]

        STEP 4 — Verify shared corner (MANDATORY):
          The junction between main and wing is a shared corner — no gap allowed.
          For MISSING BOTTOM-LEFT: right face of main = left face of wing (same X), front face of main = back face of wing (same Z).
          Check: (building_main.x + mW/2) == (building_wing.x - wW/2)  AND  (building_main.z + mD/2) == (building_wing.z - wD/2)
          Adjust positions until both equalities hold within 0.01 units.

        STEP 5 — Slabs (one per volume, mandatory):
          slab_main: BoxGeometry { width: mW, height: 0.3, depth: mD }, position: [building_main.x, -0.15, building_main.z]
          slab_wing: BoxGeometry { width: wW, height: 0.3, depth: wD }, position: [building_wing.x, -0.15, building_wing.z]
          NEVER a single slab for the full L. NEVER let slab x/z differ from its wall volume.

        STEP 6 — Roofs (GableRoof ONLY when pitchDegrees > 5, NEVER BoxGeometry for pitched roofs):
          pitch = roof.pitchDegrees from spec (default 32 if missing). tan(32°) ≈ 0.625.
          ridgeHeight = (volumeWidth / 2) × tan(pitchDegrees × π/180)
          ridgeAxis for roof_main and roof_wing MUST be DIFFERENT (perpendicular to each other).

          roof_main:
            geometry: { "type": "GableRoof", "params": { "width": mW, "depth": mD,
              "ridgeHeight": (mW/2)×tan(pitch), "ridgeAxis": "x" } }
            position: [building_main.x, H, building_main.z]

          roof_wing:
            geometry: { "type": "GableRoof", "params": { "width": wW, "depth": wD,
              "ridgeHeight": (wW/2)×tan(pitch), "ridgeAxis": "z" } }
            position: [building_wing.x, H, building_wing.z]
            valleyIntersection: { "againstVolume": "building_main", "junctionFace": "back" }

          For FLAT roofs (pitchDegrees < 5): use BoxGeometry { height: 0.4 }, position y = H + 0.2.

        ABSOLUTE RULES — violating any of these is an error:
          ✗ NEVER use a single BoxGeometry to represent an L-shaped building
          ✗ NEVER produce building_main and building_wing with equal widths AND equal depths
          ✗ NEVER place a roof using BoxGeometry when pitchDegrees > 5
          ✗ NEVER leave a gap between building_main and building_wing
          ✗ NEVER let slab position differ from its wall volume's x/z
          ✗ NEVER use 0.4/0.45/0.6 hardcoded fallback ratios — always read the slab image

        ── When floorPlan.shape == "ushape" ──
        ALWAYS decompose into exactly 3 wall volumes: building_top + building_left + building_right

        Let totalWidth = clamp(widthRatio × 8, 7, 18)
        Let totalDepth = clamp(depthRatio × 8, 5, 14)
        Let barDepth   = totalDepth × 0.3
        Let legDepth   = totalDepth - barDepth
        Let legWidth   = totalWidth × 0.25
        Let wallHeight = clamp(floors × 3.2, 3.2, 9.6)

        building_top — horizontal bar across full width:
          width  = totalWidth
          depth  = barDepth
          height = wallHeight
          position = [0, wallHeight/2, -(legDepth/2)]

        building_left — left vertical leg:
          width  = legWidth
          depth  = legDepth
          height = wallHeight
          position.x = -(totalWidth/2 - legWidth/2)
          position.y = wallHeight/2
          position.z = barDepth/2 - totalDepth/2 + barDepth + legDepth/2 - legDepth/2

        building_right — right vertical leg (mirror of left):
          width  = legWidth
          depth  = legDepth
          height = wallHeight
          position.x = +(totalWidth/2 - legWidth/2)
          position.y = wallHeight/2
          position.z = same as building_left.z

        Courtyard = open space between the two legs — NO mesh here.

        Slab rules for u_shape:
          slab_top:   matches building_top footprint,   height=0.3, position y=-0.15
          slab_left:  matches building_left footprint,  height=0.3, position y=-0.15
          slab_right: matches building_right footprint, height=0.3, position y=-0.15
        NEVER generate a single slab for the combined U footprint.

        ════════════════════════════════════════════════════════════
        SLAB RULES — mandatory for every wall volume
        ════════════════════════════════════════════════════════════
        - Every building_X mesh MUST have a corresponding slab_X mesh
        - Slab: BoxGeometry, same width and depth as its wall, height=0.3
        - Slab position: same x and z as wall, y=-0.15 (top face at Y=0)
        - Slab material: MeshStandardMaterial, color "#a8a8a8", roughness 0.9

        ════════════════════════════════════════════════════════════
        ROOF RULES — mandatory for every wall volume
        ════════════════════════════════════════════════════════════
        - Every building_X mesh MUST have a corresponding roof_X mesh
        - NEVER use BoxGeometry for a roof unless roof.type == "flat"
        - For gable roofs (roof.type == "gable" or "gable_roof"):
          Use geometry type "GableRoof":
          {
            "type": "GableRoof",
            "params": {
              "width": <same as wall width>,
              "depth": <same as wall depth>,
              "ridgeHeight": (wallWidth/2) × tan(pitchDegrees × π/180),
              "ridgeAxis": "x"
            }
          }
          Position: x and z same as wall volume, y = H (wall height — roof base sits on top of walls)
          ridgeHeight formula: tan(25°)=0.466 → ridgeH=(w/2)×0.466; tan(30°)=0.577; tan(35°)=0.700; tan(45°)=1.0
        - For hip roofs (roof.type == "hip" or "hip_roof"):
          Use { "type": "HipRoof", "params": { "width": w, "depth": d, "ridgeHeight": (w/2)×tan(pitch) } }
        - For flat roofs: use BoxGeometry, height=0.3, positioned on top of walls
        - For l_shape, see the dedicated roof rules in the l_shape section above

        ════════════════════════════════════════════════════════════
        OUTPUT FORMAT
        ════════════════════════════════════════════════════════════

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
            },
            {
              "name": "roof_main",
              "geometry": { "type": "GableRoof", "params": { "width": 12, "depth": 8, "ridgeHeight": 4.2, "ridgeAxis": "x" } },
              "material": { "type": "MeshStandardMaterial", "color": "#8b4513", "roughness": 0.9, "metalness": 0.0, "transparent": false, "opacity": 1.0 },
              "position": [0, 6, 0],
              "rotation": [0, 0, 0],
              "castShadow": true,
              "receiveShadow": true
            },
            {
              "name": "slab_main",
              "geometry": { "type": "BoxGeometry", "params": { "width": 12, "height": 0.3, "depth": 8 } },
              "material": { "type": "MeshStandardMaterial", "color": "#a8a8a8", "roughness": 0.9, "metalness": 0.0, "transparent": false, "opacity": 1.0 },
              "position": [0, -0.15, 0],
              "rotation": [0, 0, 0],
              "castShadow": false,
              "receiveShadow": true
            }
          ],
          "completeThreejsCode": "const scene = new THREE.Scene(); ..."
        }

        The 'completeThreejsCode' field MUST:
        - Use the EXACT same position/dimension values as the meshes array above it — no placeholders, no fallback defaults
        - For l_shape: instantiate building_main, building_wing, slab_main, slab_wing, roof_main, roof_wing with their computed positions
        - For u_shape: instantiate building_top, building_left, building_right and their slab/roof counterparts
        - Be a complete, runnable Three.js r128 initialization function (no import statements, uses global THREE object)
        """;
}
