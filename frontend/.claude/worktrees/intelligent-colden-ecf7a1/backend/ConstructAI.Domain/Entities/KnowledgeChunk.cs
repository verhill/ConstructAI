using ConstructAI.Domain.Enums;

namespace ConstructAI.Domain.Entities;

/// <summary>
/// Representerar ett textstycke (chunk) från lagtext eller detaljplaner
/// som används som kunskapsbas för bygglovschatboten.
/// </summary>
public class KnowledgeChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Typ av källa, t.ex. PBL, BBR eller Detaljplan.</summary>
    public KnowledgeSourceType SourceType { get; set; }

    /// <summary>Källreferens, t.ex. "PBL 9 kap. 30 §" eller "DP 1780K-123".</summary>
    public string SourceReference { get; set; } = default!;

    /// <summary>Kommunnamn — null för nationell lagtext.</summary>
    public string? Municipality { get; set; }

    /// <summary>Textinnehållet för detta chunk.</summary>
    public string Content { get; set; } = default!;

    /// <summary>
    /// Embedding-vektor — lagras som jsonb i PostgreSQL.
    /// Genereras av IEmbeddingProvider och används för semantisk sökning.
    /// </summary>
    public float[] Embedding { get; set; } = Array.Empty<float>();

    /// <summary>
    /// Identifierar vilken modell som genererade embedding-vektorn.
    /// Viktigt för att kunna re-indexera vid modellbyte.
    /// </summary>
    public string EmbeddingModel { get; set; } = default!;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// SFS-beteckning för senaste ändring, t.ex. "SFS 2025:974".
    /// Null för chunks som inte härstammar från riksdagens SFS-flöde.
    /// </summary>
    public string? LawVersion { get; set; }

    /// <summary>
    /// Datum då lagtextversionen trädde i kraft.
    /// Null om ikraftträdandedatum inte kunnat fastställas.
    /// </summary>
    public DateTimeOffset? LawValidFrom { get; set; }

    /// <summary>
    /// URL till källdokumentet, t.ex. riksdagen.se-länk.
    /// Null för chunks som indexerats från lokala seed-filer.
    /// </summary>
    public string? SourceUrl { get; set; }

    /// <summary>
    /// Tidpunkt då chunken indexerades i systemet.
    /// Sätts automatiskt av databasen via DEFAULT now().
    /// </summary>
    public DateTimeOffset IndexedAt { get; set; } = DateTimeOffset.UtcNow;
}
