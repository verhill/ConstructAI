namespace ConstructAI.Application.BuildingPermit.Services;

/// <summary>
/// Beräknar cosine similarity i C#-minnet utan pgvector-beroende.
/// </summary>
public static class VectorSimilarityCalculator
{
    /// <summary>
    /// Beräknar cosine similarity mellan två vektorer.
    /// Returnerar värde i intervallet [-1, 1] där 1 är identisk riktning.
    /// Returnerar 0 om någon vektor är nollvektorn.
    /// </summary>
    /// <exception cref="ArgumentException">Om vektorerna inte har samma dimension.</exception>
    public static float CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length)
            throw new ArgumentException(
                $"Vektorerna måste ha samma dimension (a={a.Length}, b={b.Length}).");

        float dot = 0f, normA = 0f, normB = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            dot   += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        if (normA == 0f || normB == 0f) return 0f;
        return dot / (MathF.Sqrt(normA) * MathF.Sqrt(normB));
    }
}
