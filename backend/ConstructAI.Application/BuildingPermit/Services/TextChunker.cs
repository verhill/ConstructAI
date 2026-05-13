namespace ConstructAI.Application.BuildingPermit.Services;

/// <summary>
/// Delar upp text i överlappande chunks för indexering.
/// Approximation: ~4 tecken per token → 3 200 tecken ≈ 800 tokens per chunk.
/// </summary>
public static class TextChunker
{
    public const int DefaultChunkSizeChars   = 3_200;
    public const int DefaultChunkOverlapChars = 400;

    /// <summary>
    /// Delar upp <paramref name="text"/> i chunks med angiven storlek och overlap.
    /// Det sista chunkens faktiska längd kan vara kortare än <paramref name="chunkSizeChars"/>.
    /// </summary>
    /// <param name="text">Texten att dela upp.</param>
    /// <param name="chunkSizeChars">Max tecken per chunk (default 3 200).</param>
    /// <param name="overlapChars">Antal överlappande tecken mellan chunks (default 400).</param>
    /// <returns>En ordnad lista av textstycken.</returns>
    public static IReadOnlyList<string> Chunk(
        string text,
        int chunkSizeChars   = DefaultChunkSizeChars,
        int overlapChars     = DefaultChunkOverlapChars)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Array.Empty<string>();

        if (chunkSizeChars <= overlapChars)
            throw new ArgumentException("chunkSizeChars måste vara större än overlapChars.");

        var chunks = new List<string>();
        int step   = chunkSizeChars - overlapChars;
        int start  = 0;

        while (start < text.Length)
        {
            int length = Math.Min(chunkSizeChars, text.Length - start);
            chunks.Add(text.Substring(start, length));
            start += step;
        }

        return chunks;
    }
}
