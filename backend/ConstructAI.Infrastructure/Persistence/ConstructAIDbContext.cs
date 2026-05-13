using ConstructAI.Domain.Entities;
using ConstructAI.Infrastructure.Persistence.Configurations;
using ConstructAI.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace ConstructAI.Infrastructure.Persistence;

public class ConstructAIDbContext : DbContext
{
    public ConstructAIDbContext(DbContextOptions<ConstructAIDbContext> options)
        : base(options) { }

    public DbSet<ConceptEntity>   Concepts       => Set<ConceptEntity>();
    public DbSet<FloorPlanEntity> FloorPlans     => Set<FloorPlanEntity>();
    public DbSet<KnowledgeChunk>  KnowledgeChunks => Set<KnowledgeChunk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new KnowledgeChunkConfiguration());

        modelBuilder.Entity<ConceptEntity>(b =>
        {
            b.HasKey(x => x.Id);

            b.Property(x => x.PublicId)
             .ValueGeneratedOnAdd()
             .UseIdentityByDefaultColumn();

            b.HasIndex(x => x.PublicId).IsUnique();

            b.Property(x => x.Prompt).IsRequired();
            b.Property(x => x.Preset).IsRequired();
            b.Property(x => x.ImageUrl).IsRequired();
            b.Property(x => x.CreatedAtUtc).IsRequired();

            b.HasMany(x => x.FloorPlans)
             .WithOne(x => x.Concept)
             .HasForeignKey(x => x.ConceptId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FloorPlanEntity>(b =>
        {
            b.HasKey(x => x.Id);

            b.Property(x => x.PublicId)
             .ValueGeneratedOnAdd()
             .UseIdentityByDefaultColumn();

            b.HasIndex(x => x.PublicId).IsUnique();

            b.Property(x => x.PlanJson).IsRequired();
            b.Property(x => x.CreatedAtUtc).IsRequired();

            // OBS: INTE unique på ConceptId längre (för 1–många)
            b.HasIndex(x => x.ConceptId);
        });
    }
}
