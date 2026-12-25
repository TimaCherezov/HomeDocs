using Documents.Application.Features.GetDocuments;
using Documents.Domain.Abstractions;
using Documents.Domain.Abstractions.Repositories;
using Documents.Domain.Documents;
using NSubstitute;

namespace Documents.UnitTests;

public sealed class GetDocumentsHandlerTests
{
    [Fact]
    public async Task Handle_ReturnsDocumentMetadata()
    {
        var createdAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var document = Document.Create(
            "manual.pdf",
            "application/pdf",
            1024,
            "documents/abc",
            createdAt);
        var repository = Substitute.For<IDocumentRepository>();
        repository.ListAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Document>>(new[] { document }));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        var handler = new GetDocumentsHandler(unitOfWork);

        var response = await handler.Handle(new GetDocumentsQuery(), CancellationToken.None);

        var item = Assert.Single(response);
        Assert.Equal(document.Id, item.Id);
        Assert.Equal(document.FileName, item.FileName);
        Assert.Equal(document.ContentType, item.ContentType);
        Assert.Equal(document.SizeBytes, item.SizeBytes);
        Assert.Equal("queued", item.Status);
        Assert.Equal(document.CreatedAt, item.CreatedAt);
        await repository.Received(1).ListAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReturnsEmptyList_WhenThereAreNoDocuments()
    {
        var repository = Substitute.For<IDocumentRepository>();
        repository.ListAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Document>>(Array.Empty<Document>()));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Documents.Returns(repository);
        var handler = new GetDocumentsHandler(unitOfWork);

        var response = await handler.Handle(new GetDocumentsQuery(), CancellationToken.None);

        Assert.Empty(response);
    }
}
