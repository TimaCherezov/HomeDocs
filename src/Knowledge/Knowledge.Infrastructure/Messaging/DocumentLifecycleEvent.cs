using System.Text;
using System.Text.Json;
using Knowledge.Application.Abstractions;
using Knowledge.Application.Features.DeleteDocumentIndex;
using Knowledge.Application.Features.IndexDocument;
using Knowledge.Domain.Indexing;
using Mediator;

namespace Knowledge.Infrastructure.Messaging;

internal sealed record DocumentLifecycleEvent(
    Guid EventId,
    string EventType,
    ICommand<IndexingError?>? Command,
    string? Error,
    ProcessedEvent? Source = null)
{
    private const string Uploaded = "DocumentUploaded";
    private const string Deleted = "DocumentDeleted";
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static DocumentLifecycleEvent Parse(
        byte[]? key, byte[]? value, int partition, long offset,
        string topic = "homedocs.documents.lifecycle.v1", int sourceEpoch = 1)
    {
        if (value is null)
        {
            return new(Guid.Empty, "unknown", null, "invalid_envelope");
        }

        EventEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<EventEnvelope>(value, SerializerOptions);
        }
        catch (JsonException)
        {
            return new(Guid.Empty, "unknown", null, "invalid_envelope");
        }

        if (envelope is null)
        {
            return new(Guid.Empty, "unknown", null, "invalid_envelope");
        }

        var eventType = envelope.EventType is Uploaded or Deleted ? envelope.EventType : "unknown";
        if (envelope.EventId == Guid.Empty || string.IsNullOrWhiteSpace(envelope.EventType)
            || envelope.OccurredAt == default || string.IsNullOrWhiteSpace(envelope.CorrelationId)
            || envelope.Payload.ValueKind != JsonValueKind.Object)
        {
            return new(envelope.EventId, eventType, null, "invalid_envelope");
        }

        if (envelope.SchemaVersion != 1)
        {
            return new(envelope.EventId, eventType, null, "unsupported_schema_version");
        }

        if (eventType == "unknown")
        {
            return new(envelope.EventId, eventType, null, "unsupported_event_type");
        }

        if (key is not { Length: 36 }
            || !Guid.TryParseExact(Encoding.UTF8.GetString(key), "D", out var documentId)
            || documentId == Guid.Empty)
        {
            return new(envelope.EventId, eventType, null, "invalid_document_key");
        }

        var source = new ProcessedEvent(envelope.EventId, documentId, partition, offset, topic, sourceEpoch, eventType == Deleted);
        ICommand<IndexingError?>? command;
        try
        {
            command = eventType == Uploaded ? ParseUploaded(envelope.Payload, source) : ParseDeleted(envelope.Payload, source);
        }
        catch (JsonException)
        {
            command = null;
        }

        return command is null
            ? new(envelope.EventId, eventType, null, "invalid_event_payload")
            : new(envelope.EventId, eventType, command, null, source);
    }

    private static IndexDocumentCommand? ParseUploaded(JsonElement payload, ProcessedEvent source)
    {
        var uploaded = payload.Deserialize<DocumentUploaded>(SerializerOptions);
        return uploaded is not null
            && uploaded.DocumentId == source.DocumentId
            && !string.IsNullOrWhiteSpace(uploaded.StorageKey)
            && !string.IsNullOrWhiteSpace(uploaded.FileName)
            && !string.IsNullOrWhiteSpace(uploaded.ContentType)
            && uploaded.SizeBytes > 0
            && uploaded.CreatedAt != default
            ? new IndexDocumentCommand(source, uploaded.StorageKey, uploaded.ContentType)
            : null;
    }

    private static DeleteDocumentIndexCommand? ParseDeleted(JsonElement payload, ProcessedEvent source)
    {
        var deleted = payload.Deserialize<DocumentDeleted>(SerializerOptions);
        return deleted is not null
            && deleted.DocumentId == source.DocumentId
            && !string.IsNullOrWhiteSpace(deleted.StorageKey)
            && !string.IsNullOrWhiteSpace(deleted.FileName)
            ? new DeleteDocumentIndexCommand(source)
            : null;
    }

    private sealed record EventEnvelope(
        Guid EventId, string? EventType, int SchemaVersion, DateTimeOffset OccurredAt,
        string? CorrelationId, JsonElement Payload);

    private sealed record DocumentUploaded(
        Guid DocumentId, string StorageKey, string FileName, string ContentType, long SizeBytes, DateTimeOffset CreatedAt);

    private sealed record DocumentDeleted(Guid DocumentId, string StorageKey, string FileName);
}
