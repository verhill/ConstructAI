using System.Text.Json;
using ConstructAI.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ConstructAI.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core-konfiguration för KnowledgeChunk.
/// Embedding-vektorn lagras som jsonb i PostgreSQL utan pgvector-extension.
/// SourceType lagras som string för läsbarhet i databasen.
/// </summary>
internal sealed class KnowledgeChunkConfiguration : IEntityTypeConfiguration<KnowledgeChunk>
{
    private static readonly JsonSerializerOptions JsonOpts = null!;

    // ValueComparer krävs för att EF Core ska detektera ändringar i float[]-arrayen korrekt
    private static readonly ValueComparer<float[]> EmbeddingComparer = new(
        (a, b) => a != null && b != null && a.SequenceEqual(b),
        v => v.Aggregate(0, (h, e) => HashCode.Combine(h, e.GetHashCode())),
        v => v.ToArray());

    public void Configure(EntityTypeBuilder<KnowledgeChunk> builder)
    {
        builder.ToTable("KnowledgeChunks");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.SourceType)
               .HasConversion<string>()
               .IsRequired();

        builder.Property(x => x.SourceReference)
               .IsRequired()
               .HasMaxLength(500);

        builder.Property(x => x.Municipality)
               .HasMaxLength(200);

        builder.Property(x => x.Content)
               .IsRequired();

        builder.Property(x => x.EmbeddingModel)
               .IsRequired()
               .HasMaxLength(200);

        // Belt-and-suspenders: ensure all DateTimeOffset values written to Npgsql are UTC
        var utcConverter = new ValueConverter<DateTimeOffset, DateTimeOffset>(
            v => v.ToUniversalTime(),
            v => v);
        var utcNullableConverter = new ValueConverter<DateTimeOffset?, DateTimeOffset?>(
            v => v.HasValue ? v.Value.ToUniversalTime() : v,
            v => v);

        builder.Property(x => x.CreatedAt)
               .IsRequired()
               .HasConversion(utcConverter);

        // float[] serialiseras till jsonb — enkelt att migrera till pgvector senare
        builder.Property(x => x.Embedding)
               .HasColumnType("jsonb")
               .IsRequired()
               .HasConversion(
                   v => JsonSerializer.Serialize(v, JsonOpts),
                   v => JsonSerializer.Deserialize<float[]>(v, JsonOpts) ?? Array.Empty<float>())
               .Metadata.SetValueComparer(EmbeddingComparer);

        builder.Property(x => x.LawVersion)
               .HasMaxLength(50);

        builder.Property(x => x.LawValidFrom)
               .HasConversion(utcNullableConverter);

        builder.Property(x => x.SourceUrl)
               .HasMaxLength(500);

        // IndexedAt sätts av databasen via DEFAULT now() — applikationens UtcNow är fallback
        builder.Property(x => x.IndexedAt)
               .IsRequired()
               .HasDefaultValueSql("now()")
               .HasConversion(utcConverter);

        builder.HasIndex(x => x.SourceType);
        builder.HasIndex(x => x.Municipality);
        builder.HasIndex(x => x.LawVersion);
    }
}
