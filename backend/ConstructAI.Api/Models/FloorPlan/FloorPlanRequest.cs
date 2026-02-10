namespace ConstructAI.Api.Models.FloorPlan;

public sealed class GenerateFloorPlanRequest
{
    public string? UserPrompt { get; set; }  // "3 sovrum, öppet kök, tvättstuga..."
    public int? Floors { get; set; }         // 1 eller 2 (valfritt)
    public double? TargetAreaM2 { get; set; } // valfritt (t.ex. 160)
}
