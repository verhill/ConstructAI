namespace ConstructAI.Domain.Entities;

public class Concept
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Prompt { get; set; } = default!;
    public string? Preset { get; set; }

    // Om du använder seed för reproducerbarhet per bild
    public int Seed { get; set; }

    // Spara bild-URL (om du lagrar i blob) eller base64 (inte rekommenderat i DB)
    public string ImageUrl { get; set; } = default!;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public FloorPlan? FloorPlan { get; set; } // 1-1
}
