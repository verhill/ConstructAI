namespace ConstructAI.Application.BuildingPermit.Interfaces;

/// <summary>
/// Resultat från ett hälsokontrollanrop mot embedding-providern.
/// Returneras av <see cref="IEmbeddingProvider.CheckConnectivityAsync"/>.
/// </summary>
public sealed record EmbeddingConnectivityResult(
    /// <summary>Providernamn, t.ex. "Voyage" eller "SimpleHash".</summary>
    string ProviderName,

    /// <summary>Modellnamn, t.ex. "voyage-3-large".</summary>
    string Model,

    /// <summary>Sant om API:et svarade utan fel.</summary>
    bool ApiReachable,

    /// <summary>Konfigurerat antal dimensioner.</summary>
    int ExpectedDimensions,

    /// <summary>Faktiskt antal dimensioner i det returnerade embedding-svaret.</summary>
    int ActualDimensions,

    /// <summary>Svarstid i millisekunder.</summary>
    long LatencyMs,

    /// <summary>Antal tokens förbrukade i testanropet (0 om ej tillgängligt).</summary>
    int TokensUsed,

    /// <summary>Felmeddelande om <see cref="ApiReachable"/> är false. API-nyckel är aldrig inkluderad.</summary>
    string? ErrorMessage = null);
