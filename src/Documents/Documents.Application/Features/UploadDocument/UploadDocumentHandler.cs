using Documents.Domain.Abstractions;
using Documents.Domain.Documents;
using Mediator;

namespace Documents.Application.Features.UploadDocument;

public sealed class UploadDocumentHandler(IUnitOfWork unitOfWork)
    : ICommandHandler<UploadDocumentCommand, UploadDocumentResponse>
{
    public async ValueTask<UploadDocumentResponse> Handle(
        UploadDocumentCommand command,
        CancellationToken cancellationToken)
    {
        var document = Document.Create(
            command.FileName,
            command.ContentType,
            command.SizeBytes,
            DateTimeOffset.UtcNow);

        unitOfWork.Documents.Add(document);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return UploadDocumentMapper.ToResponse(document);
    }
}
