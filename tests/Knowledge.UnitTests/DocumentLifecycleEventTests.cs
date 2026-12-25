using System.Text;
using System.Text.Json;
using Knowledge.Application.Features.DeleteDocumentIndex;
using Knowledge.Application.Features.IndexDocument;
using Knowledge.Infrastructure.Messaging;

namespace Knowledge.UnitTests;

public sealed class DocumentLifecycleEventTests
{
    internal static readonly Guid EventId = Guid.Parse("019b452e-e759-7563-97ac-b16dca45e308");
    internal static readonly Guid DocumentId = Guid.Parse("019b452e-e759-7563-97ac-b16dca45e309");

    [Fact]
    public void Parse_DispatchesUploadedV1WithOriginalStorageKey()
    {
        var result = DocumentLifecycleEvent.Parse(Key(), Envelope("DocumentUploaded"), 7, 42);

        var command = Assert.IsType<IndexDocumentCommand>(result.Command);
        Assert.Equal(EventId, command.Source.EventId);
        Assert.Equal(DocumentId, command.Source.DocumentId);
        Assert.Equal(7, command.Source.Partition);
        Assert.Equal(42, command.Source.Offset);
        Assert.Equal("documents/example", command.StorageKey);
        Assert.Equal("application/pdf", command.ContentType);
    }

    [Fact]
    public void Parse_DispatchesDeletedV1UsingDocumentId()
    {
        var result = DocumentLifecycleEvent.Parse(Key(), Envelope("DocumentDeleted"), 7, 43);

        var command = Assert.IsType<DeleteDocumentIndexCommand>(result.Command);
        Assert.Equal(DocumentId, command.Source.DocumentId);
        Assert.Equal(43, command.Source.Offset);
    }

    [Theory]
    [InlineData("DocumentUploaded", 2, "unsupported_schema_version")]
    [InlineData("DocumentUnknown", 1, "unsupported_event_type")]
    public void Parse_RejectsUnknownContract(string eventType, int version, string error)
    {
        var result = DocumentLifecycleEvent.Parse(Key(), Envelope(eventType, version), 7, 42);

        Assert.Null(result.Command);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public void Parse_RejectsDocumentIdThatDoesNotMatchPartitionKey()
    {
        var key = Encoding.UTF8.GetBytes(Guid.NewGuid().ToString("D"));
        var result = DocumentLifecycleEvent.Parse(key, Envelope("DocumentUploaded"), 7, 42);

        Assert.Null(result.Command);
        Assert.Equal("invalid_event_payload", result.Error);
    }

    internal static byte[] Key() => Encoding.UTF8.GetBytes(DocumentId.ToString("D"));

    internal static byte[] Envelope(string eventType, int version = 1)
    {
        var occurredAt = DateTimeOffset.Parse("2026-12-20T12:53:00Z");
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            eventId = EventId,
            eventType,
            schemaVersion = version,
            occurredAt,
            correlationId = "trace-123",
            payload = eventType == "DocumentDeleted"
                ? (object)new { documentId = DocumentId, storageKey = "documents/example", fileName = "example.pdf" }
                : new
                {
                    documentId = DocumentId,
                    storageKey = "documents/example",
                    fileName = "example.pdf",
                    contentType = "application/pdf",
                    sizeBytes = 12L,
                    createdAt = occurredAt
                }
        });
    }
}
