using Documents.Application.Abstractions;
using Documents.Application.Outbox;
using Documents.Domain.Documents;
using Mediator;
using Microsoft.Extensions.Logging;

namespace Documents.Application.Features.UploadDocument;

public sealed class UploadDocumentHandler(
    IUnitOfWork unitOfWork,
    IDocumentStorage storage,
    ILogger<UploadDocumentHandler> logger)
    : ICommandHandler<UploadDocumentCommand, UploadDocumentResponse>
{
    private const string StorageKeyPrefix = "documents/";

    public async ValueTask<UploadDocumentResponse> Handle(
        UploadDocumentCommand command,
        CancellationToken cancellationToken)
    {
        var storageKey = $"{StorageKeyPrefix}{Guid.CreateVersion7():N}";

        var document = Document.Create(
            command.FileName,
            command.ContentType,
            command.SizeBytes,
            storageKey,
            DateTimeOffset.UtcNow);

        await storage.SaveAsync(
            storageKey,
            command.Content,
            command.ContentType,
            cancellationToken);

        try
        {
            unitOfWork.Documents.Add(document);
            unitOfWork.Outbox.Add(
                new EventEnvelope<DocumentUploadedEvent>(
                    Guid.CreateVersion7(),
                    DocumentUploadedEvent.EventType,
                    DocumentUploadedEvent.SchemaVersion,
                    DateTimeOffset.UtcNow,
                    command.CorrelationId,
                    UploadDocumentMapper.ToDocumentUploadedEvent(document)),
                document.Id.ToString());

        }
        catch
        {
            await TryDeleteAsync(storageKey);
            throw;
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            logger.LogWarning("Preserving original after unconfirmed upload commit for document {DocumentId}",
                document.Id);
            throw;
        }

        return UploadDocumentMapper.ToResponse(document);
    }

    private async Task TryDeleteAsync(string storageKey)
    {
        try
        {
            await storage.DeleteAsync(storageKey, CancellationToken.None);
        }
        catch(Exception exception)
        {
            logger.LogError(
                exception,
                "Failed to clean up uploaded object {StorageKey}",
                storageKey);
        }
    }
}
