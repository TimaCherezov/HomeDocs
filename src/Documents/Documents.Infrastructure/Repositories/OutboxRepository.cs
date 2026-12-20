using System.Text.Json;
using Documents.Application.Abstractions;
using Documents.Application.Outbox;
using Documents.Infrastructure.Persistence;

namespace Documents.Infrastructure.Repositories;

internal sealed class OutboxRepository(DocumentsDbContext dbContext) : IOutbox
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public void Add<T>(EventEnvelope<T> envelope)
    {
        var envelopeJson = JsonSerializer.Serialize(envelope, SerializerOptions);

        dbContext.OutboxMessages.Add(new OutboxMessage(
            envelope.EventId,
            envelope.EventType,
            envelope.OccurredAt,
            DateTimeOffset.UtcNow,
            envelopeJson));
    }
}
