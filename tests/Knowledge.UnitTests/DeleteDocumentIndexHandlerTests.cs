using Knowledge.Application.Abstractions;
using Knowledge.Application.Features.DeleteDocumentIndex;
using Knowledge.Domain.Indexing;
using NSubstitute;

namespace Knowledge.UnitTests;

public sealed class DeleteDocumentIndexHandlerTests
{
    [Fact]
    public async Task Handle_SavesEmptyIndexWithEvent()
    {
        var source = new ProcessedEvent(Guid.NewGuid(), Guid.NewGuid(), 0, 3);
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new DeleteDocumentIndexHandler(unitOfWork);

        Assert.Null(await handler.Handle(new DeleteDocumentIndexCommand(source), default));

        await unitOfWork.Received(1).SaveIndexAsync(source with { IsDeletion = true },
            Arg.Is<IReadOnlyList<DocumentChunk>>(chunks => chunks.Count == 0), default);
    }
}
