namespace ConstructAI.Api.Models.FloorPlan;

public sealed class RotateFloorPlanRequest
{
    // "cw" | "ccw" (clockwise/counterclockwise)
    public string Direction { get; set; } = "cw";

    // Number of 90-degree turns
    public int QuarterTurns { get; set; } = 1;
}
