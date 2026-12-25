namespace Knowledge.Domain.Indexing;

public sealed record ProcessedEvent(
    Guid EventId,
    Guid DocumentId,
    int Partition,
    long Offset,
    string Topic = "homedocs.documents.lifecycle.v1",
    int SourceEpoch = 1,
    bool IsDeletion = false);
