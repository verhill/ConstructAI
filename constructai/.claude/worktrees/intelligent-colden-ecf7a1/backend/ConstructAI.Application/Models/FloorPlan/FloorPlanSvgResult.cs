namespace ConstructAI.Application.Models.FloorPlan;

public sealed class FloorPlanSvgResult
{
    public List<FloorPlanSvgLevel> Floors { get; set; } = new();
    public Dictionary<string, FloorPlanSvgRoomPanel> RoomData { get; set; } = new();
    public FloorPlanSvgLayoutMeta? LayoutMeta { get; set; }
}

public sealed class FloorPlanSvgLevel
{
    public int Level { get; set; }
    public string Label { get; set; } = "";
    public string SvgContent { get; set; } = "";
}

public sealed class FloorPlanSvgRoomPanel
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Area { get; set; } = "";
    public string HeaderColor { get; set; } = "";
    public string LevelLabel { get; set; } = "";
    public List<FloorPlanSvgDetailRow> Details { get; set; } = new();
    public List<string> Features { get; set; } = new();
    public string Note { get; set; } = "";
}

public sealed class FloorPlanSvgDetailRow
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
}

public sealed class FloorPlanSvgLayoutMeta
{
    public string Title { get; set; } = "Planritning";
    public string Subtitle { get; set; } = "";
    public string DefaultPanelTitle { get; set; } = "Planritning";
    public string DefaultPanelDescription { get; set; } = "";
    public string DefaultPanelStats { get; set; } = "";
    public string HintText { get; set; } = "";
}
