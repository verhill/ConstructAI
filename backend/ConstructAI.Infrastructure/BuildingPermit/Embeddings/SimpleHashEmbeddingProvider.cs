using ConstructAI.Application.BuildingPermit.Interfaces;

namespace ConstructAI.Infrastructure.BuildingPermit.Embeddings;

/// <summary>
/// Placeholder-implementation av IEmbeddingProvider som genererar deterministiska
/// pseudo-embeddings baserade på teckenhash. Gör inga nätverksanrop.
///
/// Nuvarande implementation: normaliserad 128-dim vektor beräknad från
/// teckenvärden i texten. Fungerar för integration-test av pipeline-flödet
/// men ger ej meningsfull semantisk sökning.
/// </summary>
[Obsolete("Endast för test. Använd VoyageEmbeddingProvider i körning.")]
public sealed class SimpleHashEmbeddingProvider : IEmbeddingProvider
{
    public string ModelName  => "simple-hash-placeholder-v1";
    public int    Dimensions => 128;

    /// <inheritdoc/>
    /// <remarks>Parametern <paramref name="inputType"/> ignoreras i denna implementation.</remarks>
    public Task<float[]> EmbedAsync(
        string             text,
        EmbeddingInputType inputType,
        CancellationToken  ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Text får inte vara tom.", nameof(text));

        return Task.FromResult(ComputeHash(text));
    }

    /// <inheritdoc/>
    /// <remarks>Parametern <paramref name="inputType"/> ignoreras i denna implementation.</remarks>
    public Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IEnumerable<string> texts,
        EmbeddingInputType  inputType,
        CancellationToken   ct = default)
    {
        var list = texts?.ToList()
            ?? throw new ArgumentNullException(nameof(texts));

        IReadOnlyList<float[]> result = list.Select(ComputeHash).ToList();
        return Task.FromResult(result);
    }

    /// <inheritdoc/>
    public Task<EmbeddingConnectivityResult> CheckConnectivityAsync(CancellationToken ct = default)
    {
        var sample = ComputeHash("test");
        var result = new EmbeddingConnectivityResult(
            ProviderName:       "SimpleHash",
            Model:              ModelName,
            ApiReachable:       true,
            ExpectedDimensions: Dimensions,
            ActualDimensions:   sample.Length,
            LatencyMs:          0,
            TokensUsed:         0);

        return Task.FromResult(result);
    }

    private float[] ComputeHash(string text)
    {
        var vector = new float[Dimensions];

        // Fördela teckenvärden jämnt över vektordimensionerna
        for (int i = 0; i < text.Length; i++)
        {
            int dim = i % Dimensions;
            vector[dim] += text[i] / 65536f;
        }

        // Normalisera till enhetsvektor för korrekt cosine similarity
        float norm = 0f;
        for (int i = 0; i < Dimensions; i++)
            norm += vector[i] * vector[i];

        norm = MathF.Sqrt(norm);
        if (norm > 0f)
            for (int i = 0; i < Dimensions; i++)
                vector[i] /= norm;

        return vector;
    }
}
