using Knowledge.Domain.Indexing;

namespace Knowledge.Domain.Abstractions;

public interface IProcessedEventRepository
{
    Task<bool> HasAppliedAsync(ProcessedEvent source, CancellationToken cancellationToken);
}
