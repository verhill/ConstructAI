namespace ConstructAI.Domain.Entities;

public class FloorPlan
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ConceptId { get; set; }
    public Concept Concept { get; set; } = default!;

    // Ex: JSON för planlösning (rum, ytor, koordinater)
    public string PlanJson { get; set; } = default!;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
