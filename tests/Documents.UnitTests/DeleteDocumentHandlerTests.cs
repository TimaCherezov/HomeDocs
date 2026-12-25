using Documents.Application.Abstractions;
using Documents.Application.Features.DeleteDocument;
using Documents.Domain.Abstractions;
using Documents.Domain.Abstractions.Repositories;
using Documents.Domain.Outbox;
using Documents.Domain.Documents;
using NSubstitute;

namespace Documents.UnitTests;

public sealed class DeleteDocumentHandlerTests
{
    [Fact]
    public async Task Handle_DeletesStorageObjectThenMetadataAndAddsOutboxMessage()
    {
        const string correlationId = "trace-123";
        var document = CreateDocument("documents/abc");
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(document.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(document));
        var outboxRepository = Substitute.For<IOutboxRepository>();
        EventEnvelope<DocumentDeletedEvent>? deletedEnvelope = null;
        string? partitionKey = null;
        outboxRepository
            .When(x => x.Add(
                Arg.Any<EventEnvelope<DocumentDeletedEvent>>(),
                Arg.Any<string>()))
            .Do(call =>
            {
                deletedEnvelope = call.ArgAt<EventEnvelope<DocumentDeletedEvent>>(0);
                partitionKey = call.ArgAt<string>(1);
            });
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        unitOfWork.Outbox.Returns(outboxRepository);
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(1));
        var storage = Substitute.For<IDocumentStorage>();
        storage.DeleteAsync(document.StorageKey, Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var handler = new DeleteDocumentHandler(unitOfWork, storage);

        var deleted = await handler.Handle(
            new DeleteDocumentCommand(document.Id, correlationId),
            CancellationToken.None);

        Assert.True(deleted);
        Assert.NotNull(deletedEnvelope);
        Assert.Equal(DocumentDeletedEvent.EventType, deletedEnvelope.EventType);
        Assert.Equal(DocumentDeletedEvent.SchemaVersion, deletedEnvelope.SchemaVersion);
        Assert.Equal(correlationId, deletedEnvelope.CorrelationId);
        Assert.NotEqual(Guid.Empty, deletedEnvelope.EventId);
        Assert.Equal(document.Id, deletedEnvelope.Payload.DocumentId);
        Assert.Equal(document.StorageKey, deletedEnvelope.Payload.StorageKey);
        Assert.Equal(document.FileName, deletedEnvelope.Payload.FileName);
        Assert.Equal(document.Id.ToString(), partitionKey);
        Received.InOrder(() =>
        {
            storage.DeleteAsync(document.StorageKey, Arg.Any<CancellationToken>());
            repository.Remove(document);
            outboxRepository.Add(deletedEnvelope, partitionKey!);
            unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_ReturnsFalse_WithoutSideEffects_WhenDocumentIsAlreadyDeleted()
    {
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(null));
        var outboxRepository = Substitute.For<IOutboxRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        unitOfWork.Outbox.Returns(outboxRepository);
        var storage = Substitute.For<IDocumentStorage>();
        var handler = new DeleteDocumentHandler(unitOfWork, storage);

        var deleted = await handler.Handle(
            new DeleteDocumentCommand(Guid.CreateVersion7(), "trace-123"),
            CancellationToken.None);

        Assert.False(deleted);
        await storage.DidNotReceive().DeleteAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        repository.DidNotReceive().Remove(Arg.Any<Document>());
        outboxRepository.DidNotReceive().Add(
            Arg.Any<EventEnvelope<DocumentDeletedEvent>>(),
            Arg.Any<string>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DoesNotRemoveMetadataOrAddEvent_WhenStorageDeleteFails()
    {
        var document = CreateDocument("documents/abc");
        var expectedException = new InvalidOperationException("Object storage is unavailable.");
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(document.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(document));
        var outboxRepository = Substitute.For<IOutboxRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        unitOfWork.Outbox.Returns(outboxRepository);
        var storage = Substitute.For<IDocumentStorage>();
        storage.DeleteAsync(document.StorageKey, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(expectedException));
        var handler = new DeleteDocumentHandler(unitOfWork, storage);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await handler.Handle(
                    new DeleteDocumentCommand(document.Id, "trace-123"),
                    CancellationToken.None);
            });

        Assert.Same(expectedException, exception);
        repository.DidNotReceive().Remove(Arg.Any<Document>());
        outboxRepository.DidNotReceive().Add(
            Arg.Any<EventEnvelope<DocumentDeletedEvent>>(),
            Arg.Any<string>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PropagatesDatabaseError_AfterStorageDeleteAndOutboxAdd()
    {
        var document = CreateDocument("documents/abc");
        var expectedException = new InvalidOperationException("Database is unavailable.");
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(document.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(document));
        var outboxRepository = Substitute.For<IOutboxRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        unitOfWork.Outbox.Returns(outboxRepository);
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(expectedException));
        var storage = Substitute.For<IDocumentStorage>();
        storage.DeleteAsync(document.StorageKey, Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var handler = new DeleteDocumentHandler(unitOfWork, storage);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await handler.Handle(
                    new DeleteDocumentCommand(document.Id, "trace-123"),
                    CancellationToken.None);
            });

        Assert.Same(expectedException, exception);
        await storage.Received(1).DeleteAsync(
            document.StorageKey,
            Arg.Any<CancellationToken>());
        repository.Received(1).Remove(document);
        outboxRepository.Received(1).Add(
            Arg.Any<EventEnvelope<DocumentDeletedEvent>>(),
            document.Id.ToString());
    }

    private static Document CreateDocument(string storageKey)
    {
        return Document.Create(
            "manual.pdf",
            "application/pdf",
            1024,
            storageKey,
            DateTimeOffset.UtcNow);
    }
}
