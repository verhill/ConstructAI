using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ConstructAI.Infrastructure.Persistence.Entities;

public class ConceptEntity
{
    public Guid Id { get; set; }

    public long PublicId { get; set; }
    public string? ImagePublicId { get; set; }

    public string Prompt { get; set; } = null!;
    public string Preset { get; set; } = null!;
    public int Seed { get; set; }
    public string ImageUrl { get; set; } = null!;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public ICollection<FloorPlanEntity> FloorPlans { get; set; } = new List<FloorPlanEntity>();
}
