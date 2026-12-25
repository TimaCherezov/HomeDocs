using Documents.Application.Abstractions;
using Documents.Application.Features.UploadDocument;
using Documents.Domain.Abstractions;
using Documents.Domain.Abstractions.Repositories;
using Documents.Domain.Outbox;
using Documents.Domain.Documents;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Documents.UnitTests;

public sealed class UploadDocumentHandlerTests
{
    [Fact]
    public async Task Handle_SavesDocumentAndOutboxMessageTogether()
    {
        await using var content = new MemoryStream([1, 2, 3]);
        var command = new UploadDocumentCommand(
            "manual.pdf",
            "application/pdf",
            content.Length,
            content,
            "correlation-1");

        var repository = Substitute.For<IDocumentRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(1));
        var storage = Substitute.For<IDocumentStorage>();
        storage.SaveAsync(
                Arg.Any<string>(),
                content,
                "application/pdf",
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var outboxRepository = Substitute.For<IOutboxRepository>();
        unitOfWork.Outbox.Returns(outboxRepository);
        var handler = new UploadDocumentHandler(
            unitOfWork,
            storage,
            Substitute.For<ILogger<UploadDocumentHandler>>());

        Document? addedDocument = null;
        repository.When(x => x.Add(Arg.Any<Document>()))
            .Do(call => addedDocument = call.Arg<Document>());

        EventEnvelope<DocumentUploadedEvent>? uploadedEnvelope = null;
        string? uploadedPartitionKey = null;
        outboxRepository.When(x => x.Add(
                Arg.Any<EventEnvelope<DocumentUploadedEvent>>(),
                Arg.Any<string>()))
            .Do(call =>
            {
                uploadedEnvelope = call.ArgAt<EventEnvelope<DocumentUploadedEvent>>(0);
                uploadedPartitionKey = call.ArgAt<string>(1);
            });

        var response = await handler.Handle(command, CancellationToken.None);

        var document = Assert.IsType<Document>(addedDocument);
        var envelope = Assert.IsType<EventEnvelope<DocumentUploadedEvent>>(uploadedEnvelope);
        Assert.Equal(document.Id.ToString(), uploadedPartitionKey);
        Assert.Equal(document.Id, envelope.Payload.DocumentId);
        Assert.Equal(document.StorageKey, envelope.Payload.StorageKey);
        Assert.Equal("manual.pdf", envelope.Payload.FileName);
        Assert.Equal("application/pdf", envelope.Payload.ContentType);
        Assert.Equal(3L, envelope.Payload.SizeBytes);
        Assert.Equal(document.CreatedAt, envelope.Payload.CreatedAt);
        Assert.Equal(DocumentUploadedEvent.EventType, envelope.EventType);
        Assert.Equal(DocumentUploadedEvent.SchemaVersion, envelope.SchemaVersion);
        Assert.Equal("correlation-1", envelope.CorrelationId);
        Assert.NotEqual(Guid.Empty, envelope.EventId);
        Assert.Equal("queued", response.Status);

        await storage.Received(1).SaveAsync(
            document.StorageKey,
            content,
            "application/pdf",
            Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        Received.InOrder(() =>
        {
            repository.Add(document);
            outboxRepository.Add(envelope, document.Id.ToString());
            unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_DeletesStoredObject_WhenSaveFails()
    {
        await using var content = new MemoryStream([1, 2, 3]);
        var command = new UploadDocumentCommand(
            "manual.pdf",
            "application/pdf",
            content.Length,
            content,
            "correlation-2");
        var expectedException = new InvalidOperationException("Database is unavailable.");

        var repository = Substitute.For<IDocumentRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(expectedException));
        var storage = Substitute.For<IDocumentStorage>();
        storage.SaveAsync(
                Arg.Any<string>(),
                content,
                "application/pdf",
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        storage.DeleteAsync(Arg.Any<string>(), CancellationToken.None)
            .Returns(Task.CompletedTask);
        var outboxRepository = Substitute.For<IOutboxRepository>();
        unitOfWork.Outbox.Returns(outboxRepository);
        var handler = new UploadDocumentHandler(
            unitOfWork,
            storage,
            Substitute.For<ILogger<UploadDocumentHandler>>());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await handler.Handle(command, CancellationToken.None);
            });

        Assert.Same(expectedException, exception);
        outboxRepository.Received(1).Add(
            Arg.Any<EventEnvelope<DocumentUploadedEvent>>(),
            Arg.Any<string>());
        await storage.Received(1).DeleteAsync(
            Arg.Any<string>(),
            CancellationToken.None);
    }

    [Fact]
    public async Task Handle_DoesNotAddOutboxMessage_WhenStorageSaveFails()
    {
        await using var content = new MemoryStream([1, 2, 3]);
        var command = new UploadDocumentCommand(
            "manual.pdf",
            "application/pdf",
            content.Length,
            content,
            "correlation-3");
        var expectedException = new InvalidOperationException("Object storage is unavailable.");

        var repository = Substitute.For<IDocumentRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        var storage = Substitute.For<IDocumentStorage>();
        storage.SaveAsync(
                Arg.Any<string>(),
                content,
                "application/pdf",
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(expectedException));
        var outboxRepository = Substitute.For<IOutboxRepository>();
        unitOfWork.Outbox.Returns(outboxRepository);
        var handler = new UploadDocumentHandler(
            unitOfWork,
            storage,
            Substitute.For<ILogger<UploadDocumentHandler>>());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await handler.Handle(command, CancellationToken.None);
            });

        Assert.Same(expectedException, exception);
        outboxRepository.DidNotReceive().Add(
            Arg.Any<EventEnvelope<DocumentUploadedEvent>>(),
            Arg.Any<string>());
        repository.DidNotReceive().Add(Arg.Any<Document>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
