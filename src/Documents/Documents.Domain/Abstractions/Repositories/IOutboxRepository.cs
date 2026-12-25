using Documents.Domain.Outbox;

namespace Documents.Domain.Abstractions.Repositories;

public interface IOutboxRepository
{
    void Add<T>(EventEnvelope<T> envelope, string partitionKey);

    Task<IReadOnlyList<OutboxMessage>> GetMessagesReadyForPublishingAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken);
}
