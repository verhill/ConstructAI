using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ConstructAI.Application.Design.Models;
using ConstructAI.Application.House3D.Interfaces;
using ConstructAI.Application.House3D.Models;

namespace ConstructAI.Application.House3D.Services;

/// <summary>
/// Pure mapping service: GeneratedPrompt → HouseGeometry3DResult.
/// The house footprint is taken from prompt.SelectedHouseShape (locked by user choice).
/// All visual properties (materials, colors, windows, door, roof) come from the image analysis.
/// </summary>
public sealed class GeometryBuilderService : IGeometryBuilderService
{
    private const double BaseWidthM   = 10.0;
    private const double BaseDepthM   = 8.0;
    private const double FloorHeightM = 2.8;

    public HouseGeometry3DResult Build(GeneratedPrompt prompt)
    {
        var (widthM, depthM) = ComputeDimensions(prompt);
        var floors       = Math.Max(1, prompt.Dimensions.Floors);
        var roofType     = MapRoofType(prompt.Roof.Type);
        var pitchDeg     = Math.Clamp(prompt.Roof.PitchDegrees, 0, 60);
        var ridgeHeightM = ComputeRidgeHeight(pitchDeg, depthM, roofType);
        var footprint    = MapFootprint(prompt.SelectedHouseShape);
        var facadeMat    = MapFacadeMaterial(prompt.Facade.Material, prompt.Facade.Orientation);
        var exteriorKey  = ResolveExteriorKey(prompt.Facade.Material, prompt.Facade.Orientation, prompt.Facade.ColorHex);
        var roofKey      = ResolveRoofKey(prompt.Roof.Material, prompt.Roof.ColorHex);
        var windowStyle  = MapWindowStyle(prompt.Windows.Shape);
        var entranceSide = NormalizeEntranceSide(prompt.Door.Side);

        var result = new HouseGeometry3DResult
        {
            Building = new Building3D
            {
                Footprint    = footprint,
                WidthM       = widthM,
                DepthM       = depthM,
                Floors       = floors,
                FloorHeightM = FloorHeightM,
                BasementM    = 0.3,
                LshapeInnerX = prompt.LshapeProportions?.InnerX,
                LshapeInnerY = prompt.LshapeProportions?.InnerY,
            },
            Roof = new Roof3D
            {
                Type           = roofType,
                PitchDeg       = pitchDeg,
                RidgeDirection = "longitudinal",
                OverhangM      = 0.4,
                RidgeHeightM   = ridgeHeightM,
            },
            Materials = new Materials3D
            {
                FacadeColor     = prompt.Facade.ColorHex,
                RoofColor       = prompt.Roof.ColorHex,
                WindowColor     = prompt.Windows.CasingColorHex,
                TrimColor       = !string.IsNullOrEmpty(prompt.Windows.CasingColorHex)
                                    ? prompt.Windows.CasingColorHex
                                    : prompt.Facade.ColorHex,
                FoundationColor = "#888888",
                FacadeMaterial  = facadeMat,
            },
            Facades      = MapFacades(prompt.Windows.Facades),
            Volumes      = new(),
            Door         = new Door3D { Wall = entranceSide, XRel = 0.5, WidthM = 0.95, HeightM = 2.1 },
            Meta         = new Meta3D { Style = prompt.ArchitecturalStyle, Description = "", BuildYear = EstimateBuildYear(prompt.ArchitecturalStyle) },
            ExteriorMaterial = exteriorKey,
            RoofMaterial     = roofKey,
            WindowStyle      = windowStyle,
            HasChimney       = prompt.Extras.HasChimney,
            HasGutters       = prompt.Extras.HasGutters,
            Entrance         = new Entrance3DResult { VolumeIndex = 0, Side = entranceSide, HasCanopy = prompt.Door.HasCanopy },
            Environment      = new Environment3DResult { GroundType = "grass", HasTrees = false },
        };

        return result with { ModelHash = ComputeGeometryHash(result) };
    }

    // ── Deterministic hash ───────────────────────────────────────────────────

    private static readonly JsonSerializerOptions HashSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented        = false,
    };

    private static string ComputeGeometryHash(HouseGeometry3DResult geometry)
    {
        // geometry.ModelHash is "" here — hashing the rest of the object deterministically.
        var json      = JsonSerializer.Serialize(geometry, HashSerializerOptions);
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(hashBytes);
    }

    // ── Dimension computation ────────────────────────────────────────────────

    private static (double width, double depth) ComputeDimensions(GeneratedPrompt prompt)
    {
        var wr = Math.Max(0.1, prompt.Dimensions.WidthRatio);
        var dr = Math.Max(0.1, prompt.Dimensions.DepthRatio);

        var widthM = BaseWidthM * wr;
        var depthM = BaseDepthM * dr;

        return (
            Math.Clamp(Math.Round(widthM, 1), 5.0, 30.0),
            Math.Clamp(Math.Round(depthM, 1), 4.0, 20.0)
        );
    }

    private static double ComputeRidgeHeight(double pitchDeg, double depthM, string roofType)
    {
        if (roofType == "flat") return 0.3;
        var rh = (depthM / 2.0) * Math.Tan(pitchDeg * Math.PI / 180.0);
        return Math.Clamp(Math.Round(rh, 2), 0.5, 6.0);
    }

    // ── Enum mapping ─────────────────────────────────────────────────────────

    private static string MapRoofType(string raw) => raw.ToLowerInvariant() switch
    {
        "hip"     => "hip",
        "flat"    => "flat",
        "shed"    => "shed",
        "gable" or "gabled" => "gabled",
        _         => "gabled",
    };

    private static string MapFootprint(string raw) => raw.ToLowerInvariant() switch
    {
        "l_shape" or "lshape" => "lshape",
        "u_shape" or "ushape" => "ushape",
        "square"              => "square",
        _                     => "rectangle",
    };

    private static string NormalizeEntranceSide(string raw)
    {
        var s = raw.ToLowerInvariant().Trim();
        return s is "front" or "back" or "left" or "right" ? s : "front";
    }

    // ── Facade material — orientation-aware ─────────────────────────────────

    private static string MapFacadeMaterial(string material, string orientation)
    {
        var m = material.ToLowerInvariant();
        if (new[] { "brick", "masonry", "clinker" }.Any(m.Contains)) return "brick";
        if (new[] { "wood", "timber", "siding", "cladding", "panel", "stave" }.Any(m.Contains))
            return orientation == "horizontal" ? "horizontal_cladding" : "vertical_cladding";
        return "plaster";
    }

    private static string MapWindowStyle(string shape) => shape.ToLowerInvariant() switch
    {
        "horizontal" => "narrow_horizontal",
        "square"     => "traditional",
        _            => "modern_large",
    };

    // ── MaterialMapper.ts equivalents ────────────────────────────────────────

    private static string ResolveExteriorKey(string material, string orientation, string colorHex)
    {
        var m = material.ToLowerInvariant();
        if (new[] { "wood", "timber", "siding", "cladding", "panel", "stave" }.Any(m.Contains))
            return HexLuminance(colorHex) > 0.55 ? "beige_plaster" : "wood_siding_dark";
        if (new[] { "brick", "masonry", "clinker" }.Any(m.Contains))
            return "brick_red";
        if (new[] { "plaster", "stucco", "render", "concrete", "cement" }.Any(m.Contains))
            return "concrete_plaster";
        if (new[] { "metal", "steel", "aluminium", "aluminum", "zinc", "copper" }.Any(m.Contains))
            return "metal_cladding";
        if (new[] { "stone", "granite", "limestone" }.Any(m.Contains))
            return "grey_render";
        return "concrete_plaster";
    }

    private static string ResolveRoofKey(string roofMaterial, string colorHex)
    {
        var m = roofMaterial.ToLowerInvariant();
        if (new[] { "metal", "steel", "tin", "zinc", "corrugated", "seam", "plåt" }.Any(m.Contains))
            return "dark_metal";
        if (new[] { "tile", "ceramic", "clay", "terracotta", "tegel" }.Any(m.Contains))
            return HexLuminance(colorHex) < 0.15 ? "black_tile" : "roof_tile";
        if (new[] { "asphalt", "shingles", "bitumen", "felt" }.Any(m.Contains))
            return "roof_asphalt";
        if (new[] { "concrete", "flat", "gravel" }.Any(m.Contains))
            return "concrete_grey";
        return "dark_metal";
    }

    // ── Byggår-uppskattning baserat på arkitektonisk stil ────────────────────────

    private static int EstimateBuildYear(string style) => style.ToLowerInvariant() switch
    {
        "modern" or "minimalist" or "minimalistisk" or "contemporary" => 2012,
        "scandi" or "scandinavian" or "skandinavisk" or "nordic"       => 1998,
        "classic" or "klassisk" or "traditional" or "traditionell"     => 1948,
        "industrial" or "industriell"                                  => 2018,
        "cottage" or "stuga" or "rustic" or "lantlig"                  => 1965,
        _                                                              => 2005,
    };

    private static double HexLuminance(string hex)
    {
        var h = hex.TrimStart('#');
        if (h.Length < 6) return 0.5;
        var r = Convert.ToInt32(h[..2], 16) / 255.0;
        var g = Convert.ToInt32(h[2..4], 16) / 255.0;
        var b = Convert.ToInt32(h[4..6], 16) / 255.0;
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    // ── Facade windows mapping ────────────────────────────────────────────────

    private static Dictionary<string, List<Window3D>> MapFacades(FacadesWindowsSpec facades)
    {
        return new Dictionary<string, List<Window3D>>
        {
            ["front"] = SanitizeFacadeWindows(MapWindowList(facades.Front)),
            ["back"]  = SanitizeFacadeWindows(MapWindowList(facades.Back)),
            ["left"]  = SanitizeFacadeWindows(MapWindowList(facades.Left)),
            ["right"] = SanitizeFacadeWindows(MapWindowList(facades.Right)),
        };
    }

    private static List<Window3D> MapWindowList(List<FacadeWindowSpec> list)
        => list.Select(w => new Window3D
        {
            XRel      = w.XRel,
            YFloor    = Math.Max(0, w.YFloor),   // 0-based: 0 = ground floor
            WidthRel  = w.WidthRel,
            HeightRel = w.HeightRel,
        }).ToList();

    private static List<Window3D> SanitizeFacadeWindows(List<Window3D> windows)
        => windows
            .Select(w => w with
            {
                XRel     = Math.Clamp(w.XRel,     0.1, 0.9),
                WidthRel = Math.Clamp(w.WidthRel, 0.04, 0.25),
            })
            .GroupBy(w => w.YFloor)
            .SelectMany(g => g.Take(4))
            .ToList();
}
