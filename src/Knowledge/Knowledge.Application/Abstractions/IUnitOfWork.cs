using Knowledge.Domain.Abstractions;
using Knowledge.Domain.Indexing;

namespace Knowledge.Application.Abstractions;

public interface IUnitOfWork
{
    IProcessedEventRepository ProcessedEvents { get; }

    Task<bool> ConfirmIndexAsync(ProcessedEvent source, CancellationToken cancellationToken);

    Task SaveIndexAsync(
        ProcessedEvent source,
        IReadOnlyList<DocumentChunk> chunks,
        CancellationToken cancellationToken);
}
