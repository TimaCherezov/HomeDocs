using System.Text.Json;
using Documents.Domain.Abstractions.Repositories;
using Documents.Domain.Outbox;
using Documents.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Documents.Infrastructure.Repositories;

internal sealed class OutboxRepository(DocumentsDbContext dbContext) : IOutboxRepository
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public void Add<T>(EventEnvelope<T> envelope, string partitionKey)
    {
        var envelopeJson = JsonSerializer.Serialize(envelope, SerializerOptions);

        dbContext.OutboxMessages.Add(new OutboxMessage(
            envelope.EventId,
            envelope.EventType,
            partitionKey,
            envelope.OccurredAt,
            DateTimeOffset.UtcNow,
            envelopeJson));
    }

    public async Task<IReadOnlyList<OutboxMessage>> GetMessagesReadyForPublishingAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken)
    {
        FormattableString query = $"""
            SELECT
                "EventId",
                "EventType",
                "PartitionKey",
                "OccurredAt",
                "CreatedAt",
                "EnvelopeJson",
                "ProcessedAt",
                "AttemptCount",
                "NextAttemptAt",
                "LastError"
            FROM (
                SELECT DISTINCT ON ("PartitionKey") *
                FROM "outbox_messages"
                WHERE "ProcessedAt" IS NULL
                ORDER BY "PartitionKey", "CreatedAt", "EventId"
            ) AS pending
            WHERE ("NextAttemptAt" IS NULL OR "NextAttemptAt" <= {now})
            ORDER BY "CreatedAt", "EventId"
            LIMIT {batchSize}
            """;

        return await dbContext.OutboxMessages
            .FromSql(query)
            .ToListAsync(cancellationToken);
    }
}
