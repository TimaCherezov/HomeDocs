using Knowledge.Application.Abstractions;
using Mediator;

namespace Knowledge.Application.Features.DeleteDocumentIndex;

public sealed class DeleteDocumentIndexHandler(IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteDocumentIndexCommand, IndexingError?>
{
    public async ValueTask<IndexingError?> Handle(
        DeleteDocumentIndexCommand command,
        CancellationToken cancellationToken)
    {
        await unitOfWork.SaveIndexAsync(command.Source with { IsDeletion = true }, [], cancellationToken);
        return null;
    }
}
