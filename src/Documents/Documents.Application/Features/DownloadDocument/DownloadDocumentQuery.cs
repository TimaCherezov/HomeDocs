using Mediator;

namespace Documents.Application.Features.DownloadDocument;

public sealed record DownloadDocumentQuery(Guid Id) : IQuery<DownloadDocumentResponse?>;
