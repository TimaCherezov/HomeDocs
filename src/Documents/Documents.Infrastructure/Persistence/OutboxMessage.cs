namespace Documents.Infrastructure.Persistence;

public sealed class OutboxMessage(
    Guid eventId,
    string eventType,
    DateTimeOffset occurredAt,
    DateTimeOffset createdAt,
    string envelopeJson)
{
    public Guid EventId { get; private set; } = eventId;

    public string EventType { get; private set; } = eventType;

    public DateTimeOffset OccurredAt { get; private set; } = occurredAt;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    public string EnvelopeJson { get; private set; } = envelopeJson;

    public DateTimeOffset? ProcessedAt { get; private set; }

    public int AttemptCount { get; private set; }

    public DateTimeOffset? NextAttemptAt { get; private set; }

    public string? LastError { get; private set; }
}
