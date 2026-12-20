using Documents.Application.Abstractions;
using Documents.Domain.Abstractions;
using Mediator;

namespace Documents.Application.Features.DownloadDocument;

public sealed class DownloadDocumentHandler(
    IUnitOfWork unitOfWork,
    IDocumentStorage storage)
    : IQueryHandler<DownloadDocumentQuery, DownloadDocumentResponse?>
{
    public async ValueTask<DownloadDocumentResponse?> Handle(
        DownloadDocumentQuery query,
        CancellationToken cancellationToken)
    {
        var document = await unitOfWork.Documents.GetByIdAsync(query.Id, cancellationToken);

        if (document is null)
        {
            return null;
        }

        var content = await storage.DownloadAsync(document.StorageKey, cancellationToken);

        return new DownloadDocumentResponse(
            document.FileName,
            document.ContentType,
            content);
    }
}
