namespace Documents.Application.Outbox;

public sealed class OutboxMessage(
    Guid eventId,
    string eventType,
    string partitionKey,
    DateTimeOffset occurredAt,
    DateTimeOffset createdAt,
    string envelopeJson)
{
    public Guid EventId { get; private set; } = eventId;

    public string EventType { get; private set; } = eventType;

    public string PartitionKey { get; private set; } = partitionKey;

    public DateTimeOffset OccurredAt { get; private set; } = occurredAt;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    public string EnvelopeJson { get; private set; } = envelopeJson;

    public DateTimeOffset? ProcessedAt { get; private set; }

    public int AttemptCount { get; private set; }

    public DateTimeOffset? NextAttemptAt { get; private set; }

    public string? LastError { get; private set; }

    public void MarkProcessed(DateTimeOffset processedAt)
    {
        ProcessedAt = processedAt;
        NextAttemptAt = null;
        LastError = null;
    }

    public void MarkFailed(DateTimeOffset failedAt, string error)
    {
        AttemptCount++;
        NextAttemptAt = failedAt.Add(GetRetryDelay(AttemptCount));
        LastError = error.Length > 2000 ? error[..2000] : error;
    }

    private static TimeSpan GetRetryDelay(int attemptCount)
    {
        var seconds = Math.Min(300, Math.Pow(2, Math.Min(attemptCount, 8)));
        return TimeSpan.FromSeconds(seconds);
    }
}
