namespace ConstructAI.Application.Models.Model3D;

public record HouseGeometry3DResult
{
    public Building3D Building { get; init; } = new();
    public Roof3D Roof { get; init; } = new();
    public Materials3D Materials { get; init; } = new();
    public Dictionary<string, List<Window3D>> Facades { get; init; } = new();
    public List<Volume3D> Volumes { get; init; } = new();
    public Door3D? Door { get; init; }
    public Patio3D? Patio { get; init; }
    public Meta3D Meta { get; init; } = new();

    // Extended PBR / material fields — optional, matched to HouseGeometry3D TypeScript interface.
    // When present these are used directly by SpecResolver; when absent it falls back to Materials.
    public string?              ExteriorMaterial { get; init; }
    public string?              RoofMaterial     { get; init; }
    public string?              WindowStyle      { get; init; }
    public bool?                HasChimney       { get; init; }
    public bool?                HasGutters       { get; init; }
    public Entrance3DResult?    Entrance         { get; init; }
    public Environment3DResult? Environment      { get; init; }

    /// <summary>SHA256 of the serialized geometry (camelCase, no indent). Set by GeometryBuilderService.</summary>
    public string ModelHash { get; init; } = "";
}

public record Entrance3DResult
{
    public int    VolumeIndex { get; init; } = 0;
    public string Side        { get; init; } = "front";
    public bool   HasCanopy   { get; init; } = false;
}

public record Environment3DResult
{
    public string GroundType { get; init; } = "grass";
    public bool   HasTrees   { get; init; } = false;
    public int?   TreeCount  { get; init; }
}

/// <summary>
/// A secondary architectural volume (wing, porch, annex) positioned relative
/// to the primary building's centre on the XZ plane.
/// OffsetX: metres from main-building centre, positive = right (+X).
/// OffsetZ: metres from main-building centre, positive = front (+Z).
/// </summary>
public record Volume3D
{
    public string Id { get; init; } = "volume1";
    public double OffsetX { get; init; } = 0;
    public double OffsetZ { get; init; } = 0;
    public double WidthM { get; init; } = 5;
    public double DepthM { get; init; } = 4;
    public int Floors { get; init; } = 1;
    public double FloorHeightM { get; init; } = 2.8;
    public Roof3D Roof { get; init; } = new();
    public Dictionary<string, List<Window3D>> Facades { get; init; } = new();
}

public record Building3D
{
    public string  Footprint    { get; init; } = "rectangle";
    public double  WidthM       { get; init; } = 10;
    public double  DepthM       { get; init; } = 8;
    public int     Floors       { get; init; } = 2;
    public double  FloorHeightM { get; init; } = 2.8;
    public double  BasementM    { get; init; } = 0.3;
    /// <summary>L-shape notch corner X ratio (0..1). Null = use frontend default (0.45).</summary>
    public double? LshapeInnerX { get; init; }
    /// <summary>L-shape notch corner Y ratio (0..1). Null = use frontend default (0.55).</summary>
    public double? LshapeInnerY { get; init; }
}

/// <summary>
/// Roof geometry descriptor.
/// Type: "gabled" | "flat" | "hip" | "shed"
/// RidgeDirection: "longitudinal" (along width) | "transverse" (along depth)
/// </summary>
public record Roof3D
{
    public string Type { get; init; } = "gabled";
    public double PitchDeg { get; init; } = 35;
    public string RidgeDirection { get; init; } = "longitudinal";
    public double OverhangM { get; init; } = 0.4;
    public double RidgeHeightM { get; init; } = 2.5;
}

public record Materials3D
{
    public string FacadeColor { get; init; } = "#e8e0d0";
    public string RoofColor { get; init; } = "#2a2a2a";
    public string WindowColor { get; init; } = "#4a6878";
    public string TrimColor { get; init; } = "#1a1a1a";
    public string FoundationColor { get; init; } = "#888888";
    /// <summary>"plaster" | "vertical_cladding" | "horizontal_cladding" | "brick"</summary>
    public string FacadeMaterial { get; init; } = "plaster";
}

/// <summary>
/// A window on a facade.
/// XRel: horizontal center position 0..1 across the facade width.
/// YFloor: floor number (1 = ground floor).
/// WidthRel: width as fraction of facade width (0..1).
/// HeightRel: height as fraction of floor height (0..1).
/// </summary>
public record Window3D
{
    public double XRel { get; init; } = 0.5;
    public int YFloor { get; init; } = 1;
    public double WidthRel { get; init; } = 0.12;
    public double HeightRel { get; init; } = 0.4;
}

/// <summary>
/// Entrance door on a facade wall.
/// XRel: horizontal center 0..1. HeightM: door height in metres (typ 2.0–2.2).
/// WidthM: door width in metres (typ 0.9–1.2).
/// </summary>
public record Door3D
{
    public string Wall { get; init; } = "front";
    public double XRel { get; init; } = 0.5;
    public double WidthM { get; init; } = 0.95;
    public double HeightM { get; init; } = 2.1;
}

/// <summary>
/// Outdoor patio / terrace slab adjacent to a facade wall.
/// WidthM: extent along the wall. DepthM: how far it protrudes from the wall.
/// </summary>
public record Patio3D
{
    public string Wall { get; init; } = "front";
    public double WidthM { get; init; } = 4.0;
    public double DepthM { get; init; } = 2.5;
}

public record Meta3D
{
    public string Style { get; init; } = "modern";
    public string Description { get; init; } = "";
    /// <summary>Uppskattat byggår (t.ex. 1985). Null om okänt.</summary>
    public int? BuildYear { get; init; }
}
