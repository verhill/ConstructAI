using ConstructAI.Infrastructure.Persistence.Entities;

public class FloorPlanEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ConceptId { get; set; }
    public ConceptEntity Concept { get; set; } = null!;

    public long PublicId { get; set; } // identity

    public string PlanJson { get; set; } = null!;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
