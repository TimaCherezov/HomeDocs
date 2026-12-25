using Documents.Application.Abstractions;
using Documents.Domain.Abstractions;
using Documents.Domain.Outbox;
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
        unitOfWork.Outbox.Add(
            new EventEnvelope<DocumentDeletedEvent>(
                Guid.CreateVersion7(),
                DocumentDeletedEvent.EventType,
                DocumentDeletedEvent.SchemaVersion,
                DateTimeOffset.UtcNow,
                command.CorrelationId,
                new DocumentDeletedEvent(
                    document.Id,
                    document.StorageKey,
                    document.FileName)),
            document.Id.ToString());

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return true;
    }
}
