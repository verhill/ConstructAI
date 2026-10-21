namespace ConstructAI.Application.BuildingPermit.Interfaces;

/// <summary>
/// Anger hur texten ska användas — Voyage AI ger bättre träffar när
/// indexeringstexten och frågetexten kodas med rätt input_type.
/// </summary>
public enum EmbeddingInputType
{
    /// <summary>Används vid indexering av knowledge chunks.</summary>
    Document,

    /// <summary>Används vid kodning av en användares söksträng.</summary>
    Query
}

/// <summary>
/// Abstraherar generering av embedding-vektorer för semantisk sökning.
/// Implementeras som singleton eftersom modellsessionen är kostsam att skapa.
/// </summary>
public interface IEmbeddingProvider
{
    /// <summary>Identifierar embedding-modellen, t.ex. "voyage-3-large".</summary>
    string ModelName { get; }

    /// <summary>Antal dimensioner i vektorn.</summary>
    int Dimensions { get; }

    /// <summary>
    /// Genererar en embedding-vektor för en enstaka text.
    /// </summary>
    /// <param name="text">Text att bädda in.</param>
    /// <param name="inputType">Anger om texten är ett dokument eller en söksträng.</param>
    /// <param name="ct">Avbokningstoken.</param>
    /// <returns>Float-array med längden <see cref="Dimensions"/>.</returns>
    Task<float[]> EmbedAsync(string text, EmbeddingInputType inputType, CancellationToken ct = default);

    /// <summary>
    /// Genererar embedding-vektorer för en batch av texter i ett enda API-anrop.
    /// Resultatlistan matchar inmatningsordningen.
    /// Batcher större än providerens maxgräns delas upp automatiskt.
    /// </summary>
    /// <param name="texts">Texter att bädda in.</param>
    /// <param name="inputType">Anger om texterna är dokument eller söksträngar.</param>
    /// <param name="ct">Avbokningstoken.</param>
    Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IEnumerable<string> texts,
        EmbeddingInputType inputType,
        CancellationToken ct = default);

    /// <summary>
    /// Gör ett testanrop och returnerar anslutningsstatus, latens och tokenförbrukning.
    /// Används av hälsocheck-endpointen.
    /// </summary>
    Task<EmbeddingConnectivityResult> CheckConnectivityAsync(CancellationToken ct = default);
}
