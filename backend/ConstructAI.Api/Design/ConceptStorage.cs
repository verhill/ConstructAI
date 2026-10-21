using System.Collections.Concurrent;

namespace ConstructAI.Api.Storage;

public sealed record ConceptRecord(
    string ConceptId,
    string FinalPrompt,
    string ImageDataUrl,
    DateTimeOffset CreatedAtUtc
);

public interface IConceptStore
{
    void Upsert(ConceptRecord record);
    bool TryGet(string conceptId, out ConceptRecord record);
}

public sealed class InMemoryConceptStore : IConceptStore
{
    private readonly ConcurrentDictionary<string, ConceptRecord> _map = new();

    public void Upsert(ConceptRecord record) => _map[record.ConceptId] = record;

    public bool TryGet(string conceptId, out ConceptRecord record)
        => _map.TryGetValue(conceptId, out record!);
}

