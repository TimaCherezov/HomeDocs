using Documents.Application.Abstractions;
using Documents.Application.Features.DeleteDocument;
using Documents.Domain.Abstractions;
using Documents.Domain.Documents;
using NSubstitute;

namespace Documents.UnitTests;

public sealed class DeleteDocumentHandlerTests
{
    [Fact]
    public async Task Handle_DeletesStorageObjectThenMetadata()
    {
        var document = CreateDocument("documents/abc");
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(document.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(document));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(1));
        var storage = Substitute.For<IDocumentStorage>();
        storage.DeleteAsync(document.StorageKey, Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var handler = new DeleteDocumentHandler(unitOfWork, storage);

        var deleted = await handler.Handle(
            new DeleteDocumentCommand(document.Id),
            CancellationToken.None);

        Assert.True(deleted);
        Received.InOrder(() =>
        {
            storage.DeleteAsync(document.StorageKey, Arg.Any<CancellationToken>());
            repository.Remove(document);
            unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_ReturnsFalse_WhenDocumentNotFound()
    {
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(null));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        var storage = Substitute.For<IDocumentStorage>();
        var handler = new DeleteDocumentHandler(unitOfWork, storage);

        var deleted = await handler.Handle(
            new DeleteDocumentCommand(Guid.CreateVersion7()),
            CancellationToken.None);

        Assert.False(deleted);
        await storage.DidNotReceive().DeleteAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        repository.DidNotReceive().Remove(Arg.Any<Document>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DoesNotRemoveMetadata_WhenStorageDeleteFails()
    {
        var document = CreateDocument("documents/abc");
        var expectedException = new InvalidOperationException("Object storage is unavailable.");
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(document.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(document));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        var storage = Substitute.For<IDocumentStorage>();
        storage.DeleteAsync(document.StorageKey, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(expectedException));
        var handler = new DeleteDocumentHandler(unitOfWork, storage);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await handler.Handle(
                    new DeleteDocumentCommand(document.Id),
                    CancellationToken.None);
            });

        Assert.Same(expectedException, exception);
        repository.DidNotReceive().Remove(Arg.Any<Document>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PropagatesDatabaseError_AfterStorageDelete()
    {
        var document = CreateDocument("documents/abc");
        var expectedException = new InvalidOperationException("Database is unavailable.");
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(document.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(document));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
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
                    new DeleteDocumentCommand(document.Id),
                    CancellationToken.None);
            });

        Assert.Same(expectedException, exception);
        await storage.Received(1).DeleteAsync(
            document.StorageKey,
            Arg.Any<CancellationToken>());
        repository.Received(1).Remove(document);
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
