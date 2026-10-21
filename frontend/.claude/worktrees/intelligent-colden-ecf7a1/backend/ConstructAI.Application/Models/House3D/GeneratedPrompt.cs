using System.Text.RegularExpressions;

namespace ConstructAI.Application.Models.House3D;

public class GeneratedPrompt
{
    public string ArchitecturalStyle { get; set; } = "";
    public DimensionsSpec Dimensions { get; set; } = new();
    public FacadeSpec Facade { get; set; } = new();
    public RoofPromptSpec Roof { get; set; } = new();
    public WindowsSpec Windows { get; set; } = new();
    public DoorsSpec Doors { get; set; } = new();
    public FoundationSpec Foundation { get; set; } = new();
    public FloorPlanPromptSpec FloorPlan { get; set; } = new();
    public LightingSpec Lighting { get; set; } = new();
    public List<string> SpecialFeatures { get; set; } = new();
    public string ThreejsModelingNotes { get; set; } = "";

    /// <summary>
    /// Normalizes all values for deterministic output:
    /// - Rounds floats to max 2 decimals
    /// - Sorts string[] alphabetically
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
            Floors      = raw.Dimensions.Floors
        },
        Facade = new FacadeSpec
        {
            PrimaryMaterial   = NormalizeEnumString(raw.Facade.PrimaryMaterial),
            SecondaryMaterial = NormalizeEnumString(raw.Facade.SecondaryMaterial),
            ColorPrimary      = NormalizeColor(raw.Facade.ColorPrimary),
            ColorSecondary    = NormalizeColor(raw.Facade.ColorSecondary)
        },
        Roof = new RoofPromptSpec
        {
            Type         = NormalizeEnumString(raw.Roof.Type),
            Material     = NormalizeEnumString(raw.Roof.Material),
            Color        = NormalizeColor(raw.Roof.Color),
            PitchDegrees = RoundFloat(raw.Roof.PitchDegrees)
        },
        Windows = new WindowsSpec
        {
            Style      = NormalizeEnumString(raw.Windows.Style),
            TotalCount = raw.Windows.TotalCount,
            FrameColor = NormalizeColor(raw.Windows.FrameColor)
        },
        Doors = new DoorsSpec
        {
            FrontStyle = NormalizeEnumString(raw.Doors.FrontStyle),
            Color      = NormalizeColor(raw.Doors.Color)
        },
        Foundation = new FoundationSpec
        {
            Type              = NormalizeEnumString(raw.Foundation.Type),
            VisibleHeightCm   = RoundFloat(raw.Foundation.VisibleHeightCm)
        },
        FloorPlan = new FloorPlanPromptSpec
        {
            Shape            = NormalizeEnumString(raw.FloorPlan.Shape),
            RoomCount        = raw.FloorPlan.RoomCount,
            HasGarage        = raw.FloorPlan.HasGarage,
            TotalSqmEstimate = RoundFloat(raw.FloorPlan.TotalSqmEstimate)
        },
        Lighting = new LightingSpec
        {
            TimeOfDay       = NormalizeEnumString(raw.Lighting.TimeOfDay),
            ShadowDirection = NormalizeEnumString(raw.Lighting.ShadowDirection)
        },
        SpecialFeatures      = raw.SpecialFeatures.Select(NormalizeEnumString).OrderBy(x => x).ToList(),
        ThreejsModelingNotes = raw.ThreejsModelingNotes?.Trim() ?? ""
    };

    private static double RoundFloat(double value) => Math.Round(value, 2);

    private static string NormalizeEnumString(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        // Convert "Hip Roof" → "hip_roof", "flat" → "flat"
        var lower = raw.Trim().ToLowerInvariant();
        // Replace spaces/hyphens with underscores
        lower = Regex.Replace(lower, @"[\s\-]+", "_");
        return lower;
    }

    private static string NormalizeColor(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "#808080";

        var trimmed = raw.Trim();

        // Already a 6-digit hex color
        if (Regex.IsMatch(trimmed, @"^#[0-9a-fA-F]{6}$"))
            return trimmed.ToLowerInvariant();

        // 3-digit hex: expand to 6-digit
        if (Regex.IsMatch(trimmed, @"^#[0-9a-fA-F]{3}$"))
        {
            var r = trimmed[1]; var g = trimmed[2]; var b = trimmed[3];
            return $"#{r}{r}{g}{g}{b}{b}".ToLowerInvariant();
        }

        // Common CSS named colors → hex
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

public class DimensionsSpec
{
    public double WidthRatio  { get; set; }
    public double DepthRatio  { get; set; }
    public double HeightRatio { get; set; }
    public int    Floors      { get; set; }
}

public class FacadeSpec
{
    public string PrimaryMaterial   { get; set; } = "";
    public string SecondaryMaterial { get; set; } = "";
    public string ColorPrimary      { get; set; } = "#808080";
    public string ColorSecondary    { get; set; } = "#808080";
}

public class RoofPromptSpec
{
    public string Type         { get; set; } = "gable";
    public string Material     { get; set; } = "";
    public string Color        { get; set; } = "#808080";
    public double PitchDegrees { get; set; }
}

public class WindowsSpec
{
    public string Style      { get; set; } = "";
    public int    TotalCount { get; set; }
    public string FrameColor { get; set; } = "#808080";
}

public class DoorsSpec
{
    public string FrontStyle { get; set; } = "";
    public string Color      { get; set; } = "#808080";
}

public class FoundationSpec
{
    public string Type            { get; set; } = "";
    public double VisibleHeightCm { get; set; }
}

public class FloorPlanPromptSpec
{
    public string Shape            { get; set; } = "rectangle";
    public int    RoomCount        { get; set; }
    public bool   HasGarage        { get; set; }
    public double TotalSqmEstimate { get; set; }
}

public class LightingSpec
{
    public string TimeOfDay       { get; set; } = "midday";
    public string ShadowDirection { get; set; } = "south";
}
