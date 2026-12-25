using Documents.Application.Abstractions;
using Documents.Application.Features.DownloadDocument;
using Documents.Domain.Abstractions;
using Documents.Domain.Abstractions.Repositories;
using Documents.Domain.Documents;
using NSubstitute;

namespace Documents.UnitTests;

public sealed class DownloadDocumentHandlerTests
{
    [Fact]
    public async Task Handle_ReturnsFileAndUsesDocumentStorageKey()
    {
        var document = CreateDocument("documents/abc");
        await using var content = new MemoryStream([1, 2, 3]);
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(document.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(document));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        var storage = Substitute.For<IDocumentStorage>();
        storage.DownloadAsync(document.StorageKey, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Stream>(content));
        var handler = new DownloadDocumentHandler(unitOfWork, storage);

        var response = await handler.Handle(
            new DownloadDocumentQuery(document.Id),
            CancellationToken.None);

        var downloaded = Assert.IsType<DownloadDocumentResponse>(response);
        Assert.Equal(document.FileName, downloaded.FileName);
        Assert.Equal(document.ContentType, downloaded.ContentType);
        Assert.Same(content, downloaded.Content);
        await storage.Received(1).DownloadAsync(
            document.StorageKey,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReturnsNull_WhenDocumentNotFound()
    {
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(null));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        var storage = Substitute.For<IDocumentStorage>();
        var handler = new DownloadDocumentHandler(unitOfWork, storage);

        var response = await handler.Handle(
            new DownloadDocumentQuery(Guid.CreateVersion7()),
            CancellationToken.None);

        Assert.Null(response);
        await storage.DidNotReceive().DownloadAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PropagatesStorageError()
    {
        var document = CreateDocument("documents/abc");
        var expectedException = new InvalidOperationException("Object storage is unavailable.");
        var repository = Substitute.For<IDocumentRepository>();
        repository.GetByIdAsync(document.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Document?>(document));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        var storage = Substitute.For<IDocumentStorage>();
        storage.DownloadAsync(document.StorageKey, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Stream>(expectedException));
        var handler = new DownloadDocumentHandler(unitOfWork, storage);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await handler.Handle(
                    new DownloadDocumentQuery(document.Id),
                    CancellationToken.None);
            });

        Assert.Same(expectedException, exception);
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
