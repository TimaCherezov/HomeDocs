using Documents.Application.Abstractions;
using Documents.Domain.Abstractions;
using Mediator;

namespace Documents.Application.Features.DeleteDocument;

public sealed class DeleteDocumentHandler(
    IUnitOfWork unitOfWork,
    IDocumentStorage storage)
    : ICommandHandler<DeleteDocumentCommand, bool>
{
    public async ValueTask<bool> Handle(
        DeleteDocumentCommand command,
        CancellationToken cancellationToken)
    {
        var document = await unitOfWork.Documents.GetByIdAsync(command.Id, cancellationToken);

        if (document is null)
        {
            return false;
        }

        await storage.DeleteAsync(document.StorageKey, cancellationToken);

        unitOfWork.Documents.Remove(document);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return true;
    }
}
