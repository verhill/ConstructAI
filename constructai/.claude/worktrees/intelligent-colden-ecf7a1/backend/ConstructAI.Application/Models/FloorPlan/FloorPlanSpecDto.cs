namespace ConstructAI.Application.Models.FloorPlan;

using System.Text.Json.Serialization;

// --------------------
// Geometry primitives
// --------------------

public sealed class Vec2Dto
{
    [JsonPropertyName("xM")]
    public double XM { get; set; }

    [JsonPropertyName("yM")]
    public double YM { get; set; }
}

// --------------------
// Walls / Openings
// --------------------

public sealed class WallSegmentDto
{
    public string Id { get; set; } = default!;
    public int Level { get; set; }

    public Vec2Dto A { get; set; } = new();
    public Vec2Dto B { get; set; } = new();

    public double ThicknessM { get; set; }
    public bool IsExterior { get; set; }
}

public sealed class DoorDto
{
    public string Id { get; set; } = default!;
    public int Level { get; set; }

    public string WallId { get; set; } = default!;

    public double OffsetM { get; set; }
    public double WidthM { get; set; }

    // "left" | "right"
    public string Swing { get; set; } = "right";
}

public sealed class WindowDto
{
    public string Id { get; set; } = default!;
    public int Level { get; set; }

    public string WallId { get; set; } = default!;

    public double OffsetM { get; set; }
    public double WidthM { get; set; }
}

// --------------------
// Rooms
// --------------------

public sealed class RoomPolygonDto
{
    public string Id { get; set; } = default!;
    public int Level { get; set; }

    // hall | stairs | living | kitchen | bedroom | bathroom | storage | etc
    public string Type { get; set; } = default!;
    public string Label { get; set; } = default!;

    public List<Vec2Dto> Polygon { get; set; } = new();

    public double AreaM2 { get; set; }
}

// --------------------
// Level
// --------------------

public sealed class FloorPlanLevelDto
{
    public int Level { get; set; }

    public double WidthM { get; set; }
    public double DepthM { get; set; }

    public List<WallSegmentDto> Walls { get; set; } = new();
    public List<RoomPolygonDto> Rooms { get; set; } = new();
    public List<DoorDto> Doors { get; set; } = new();
    public List<WindowDto> Windows { get; set; } = new();
}

// --------------------
// Root spec
// --------------------

public sealed class FloorPlanSpecDto
{
    // Keep as string – matches OpenAI JSON
    public string ConceptId { get; set; } = default!;

    // ISO-8601 string from AI
    public string CreatedAt { get; set; } = default!;

    public int Seed { get; set; }

    public List<FloorPlanLevelDto> Levels { get; set; } = new();
}
