using Knowledge.Application.Abstractions;
using Knowledge.Domain.Indexing;
using Mediator;

namespace Knowledge.Application.Features.IndexDocument;

public sealed record IndexDocumentCommand(
    ProcessedEvent Source,
    string StorageKey,
    string ContentType) : ICommand<IndexingError?>
{
    // One command instance is retried for this Kafka delivery.
    internal Dictionary<string, float[]> GeneratedEmbeddings { get; } = new(StringComparer.Ordinal);
}
