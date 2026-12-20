using Documents.Application.Outbox;

namespace Documents.Application.Abstractions;

public interface IOutboxRepository
{
    void Add<T>(EventEnvelope<T> envelope, string partitionKey);

    Task<IReadOnlyList<OutboxMessage>> GetMessagesReadyForPublishingAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken);
}
