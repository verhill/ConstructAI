using System.Text.RegularExpressions;

namespace ConstructAI.Application.Models.House3D;

public class GeneratedPrompt
{
    public string          ArchitecturalStyle { get; set; } = "";
    public DimensionsSpec  Dimensions         { get; set; } = new();
    public FacadeAnalysis  Facade             { get; set; } = new();
    public RoofAnalysis    Roof               { get; set; } = new();
    public WindowsAnalysis Windows            { get; set; } = new();
    public DoorAnalysis    Door               { get; set; } = new();
    public ExtrasAnalysis  Extras             { get; set; } = new();

    /// <summary>Set by the controller from the user's shape choice. Never populated by Claude.</summary>
    public string SelectedHouseShape { get; set; } = "rectangle";
    /// <summary>L-shape notch proportions extracted from slab image. Null when not provided.</summary>
    public LshapeProportions? LshapeProportions { get; set; }

    /// <summary>
    /// Normalizes all values for deterministic output:
    /// - Rounds floats to max 2 decimals
    /// - Converts color strings to lowercase hex
    /// - Converts enum-like strings to lowercase snake_case
    /// </summary>
    public static GeneratedPrompt Normalize(GeneratedPrompt raw) => new()
    {
        ArchitecturalStyle = NormalizeEnumString(raw.ArchitecturalStyle),
        Dimensions = new DimensionsSpec
        {
            WidthRatio  = RoundFloat(raw.Dimensions.WidthRatio),
            DepthRatio  = RoundFloat(raw.Dimensions.DepthRatio),
            HeightRatio = RoundFloat(raw.Dimensions.HeightRatio),
            Floors      = raw.Dimensions.Floors,
        },
        Facade = new FacadeAnalysis
        {
            Material    = NormalizeEnumString(raw.Facade.Material),
            ColorHex    = NormalizeColor(raw.Facade.ColorHex),
            Orientation = NormalizeEnumString(raw.Facade.Orientation),
            IsSmooth    = raw.Facade.IsSmooth,
        },
        Roof = new RoofAnalysis
        {
            Type         = NormalizeEnumString(raw.Roof.Type),
            Material     = NormalizeEnumString(raw.Roof.Material),
            ColorHex     = NormalizeColor(raw.Roof.ColorHex),
            PitchDegrees = RoundFloat(raw.Roof.PitchDegrees),
        },
        Windows = new WindowsAnalysis
        {
            Shape          = NormalizeEnumString(raw.Windows.Shape),
            CasingMaterial = NormalizeEnumString(raw.Windows.CasingMaterial),
            CasingColorHex = NormalizeColor(raw.Windows.CasingColorHex),
            Facades        = NormalizeFacadesWindowsSpec(raw.Windows.Facades),
        },
        Door = new DoorAnalysis
        {
            Side      = NormalizeEnumString(raw.Door.Side),
            Material  = NormalizeEnumString(raw.Door.Material),
            ColorHex  = NormalizeColor(raw.Door.ColorHex),
            HasCanopy = raw.Door.HasCanopy,
        },
        Extras = new ExtrasAnalysis
        {
            HasChimney = raw.Extras.HasChimney,
            HasGutters = raw.Extras.HasGutters,
            HasBalcony = raw.Extras.HasBalcony,
        },
        // SelectedHouseShape is set by the controller AFTER Normalize() — keep default here.
        SelectedHouseShape = raw.SelectedHouseShape,
        LshapeProportions  = raw.LshapeProportions is null ? null : new LshapeProportions
        {
            InnerX = Math.Clamp(Math.Round(raw.LshapeProportions.InnerX, 2), 0.2, 0.8),
            InnerY = Math.Clamp(Math.Round(raw.LshapeProportions.InnerY, 2), 0.2, 0.8),
        },
    };

    private static FacadesWindowsSpec NormalizeFacadesWindowsSpec(FacadesWindowsSpec? raw)
    {
        if (raw is null) return new();
        return new FacadesWindowsSpec
        {
            Front = NormalizeFacadeWindowList(raw.Front),
            Back  = NormalizeFacadeWindowList(raw.Back),
            Left  = NormalizeFacadeWindowList(raw.Left),
            Right = NormalizeFacadeWindowList(raw.Right),
        };
    }

    private static List<FacadeWindowSpec> NormalizeFacadeWindowList(List<FacadeWindowSpec>? list)
    {
        if (list is null or { Count: 0 }) return new();
        return list.Select(w => new FacadeWindowSpec
        {
            XRel      = Math.Clamp(RoundFloat(w.XRel),      0.01, 0.99),
            YFloor    = Math.Max(0, w.YFloor),               // 0-based: 0 = ground floor
            WidthRel  = Math.Clamp(RoundFloat(w.WidthRel),  0.04, 0.8),
            HeightRel = Math.Clamp(RoundFloat(w.HeightRel), 0.1,  0.9),
        }).ToList();
    }

    private static double RoundFloat(double value) => Math.Round(value, 2);

    private static string NormalizeEnumString(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var lower = raw.Trim().ToLowerInvariant();
        lower = Regex.Replace(lower, @"[\s\-]+", "_");
        return lower;
    }

    private static string NormalizeColor(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "#808080";

        var trimmed = raw.Trim();

        if (Regex.IsMatch(trimmed, @"^#[0-9a-fA-F]{6}$"))
            return trimmed.ToLowerInvariant();

        if (Regex.IsMatch(trimmed, @"^#[0-9a-fA-F]{3}$"))
        {
            var r = trimmed[1]; var g = trimmed[2]; var b = trimmed[3];
            return $"#{r}{r}{g}{g}{b}{b}".ToLowerInvariant();
        }

        return CssNameToHex(trimmed.ToLowerInvariant()) ?? "#808080";
    }

    private static string? CssNameToHex(string name) => name switch
    {
        "white"    => "#ffffff",
        "black"    => "#000000",
        "red"      => "#ff0000",
        "green"    => "#008000",
        "blue"     => "#0000ff",
        "gray" or "grey" => "#808080",
        "lightgray" or "light gray" or "lightgrey" or "light grey" => "#d3d3d3",
        "darkgray" or "dark gray" or "darkgrey" or "dark grey" => "#a9a9a9",
        "beige"    => "#f5f5dc",
        "brown"    => "#a52a2a",
        "yellow"   => "#ffff00",
        "orange"   => "#ffa500",
        "purple"   => "#800080",
        "pink"     => "#ffc0cb",
        "navy"     => "#000080",
        "teal"     => "#008080",
        "silver"   => "#c0c0c0",
        "cream"    => "#fffdd0",
        "ivory"    => "#fffff0",
        "sand"     => "#c2b280",
        "terracotta" => "#e2725b",
        _ => null
    };
}

// ── Kept as-is: reused by WindowsAnalysis.Facades ────────────────────────────

public class DimensionsSpec
{
    public double WidthRatio  { get; set; }
    public double DepthRatio  { get; set; }
    public double HeightRatio { get; set; }
    public int    Floors      { get; set; }
}

public class FacadeWindowSpec
{
    public double XRel      { get; set; } = 0.5;
    public int    YFloor    { get; set; } = 0;    // 0-based: 0 = ground floor
    public double WidthRel  { get; set; } = 0.12;
    public double HeightRel { get; set; } = 0.4;
}

public class FacadesWindowsSpec
{
    public List<FacadeWindowSpec> Front { get; set; } = new();
    public List<FacadeWindowSpec> Back  { get; set; } = new();
    public List<FacadeWindowSpec> Left  { get; set; } = new();
    public List<FacadeWindowSpec> Right { get; set; } = new();
}

// ── New analysis classes ──────────────────────────────────────────────────────

public class FacadeAnalysis
{
    /// <summary>"wood" | "plaster" | "brick" | "concrete" | "metal"</summary>
    public string Material    { get; set; } = "";
    public string ColorHex    { get; set; } = "#808080";
    /// <summary>"vertical" | "horizontal" | "" — only meaningful for wood cladding.</summary>
    public string Orientation { get; set; } = "";
    public bool   IsSmooth    { get; set; } = true;
}

public class RoofAnalysis
{
    /// <summary>"gabled" | "hip" | "flat" | "shed"</summary>
    public string Type         { get; set; } = "gabled";
    /// <summary>"metal" | "tile" | "asphalt" | "concrete"</summary>
    public string Material     { get; set; } = "";
    public string ColorHex     { get; set; } = "#333333";
    public double PitchDegrees { get; set; } = 35;
}

public class WindowsAnalysis
{
    /// <summary>"rectangular" | "square" | "horizontal" | "vertical"</summary>
    public string Shape          { get; set; } = "";
    /// <summary>"wood" | "metal" | "none"</summary>
    public string CasingMaterial { get; set; } = "";
    public string CasingColorHex { get; set; } = "#ffffff";
    /// <summary>Per-facade window placement derived from image analysis.</summary>
    public FacadesWindowsSpec Facades { get; set; } = new();
}

public class DoorAnalysis
{
    /// <summary>"front" | "back" | "left" | "right"</summary>
    public string Side      { get; set; } = "front";
    /// <summary>"wood" | "metal" | "glass"</summary>
    public string Material  { get; set; } = "wood";
    public string ColorHex  { get; set; } = "#4a3728";
    public bool   HasCanopy { get; set; }
}

public class ExtrasAnalysis
{
    public bool HasChimney { get; set; }
    public bool HasGutters { get; set; }
    public bool HasBalcony { get; set; }
}

/// <summary>
/// L-shape notch corner in normalised [0,1]² coords.
/// InnerX: how far from left the notch starts (wing width = (1-InnerX)·W).
/// InnerY: how far from top the notch starts (main bar depth = (1-InnerY)·D).
/// Extracted from the slab/foundation image when provided.
/// </summary>
public class LshapeProportions
{
    public double InnerX { get; set; } = 0.45;
    public double InnerY { get; set; } = 0.55;
}
