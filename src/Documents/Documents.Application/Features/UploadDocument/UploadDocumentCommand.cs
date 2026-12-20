using Mediator;

namespace Documents.Application.Features.UploadDocument;

public sealed record UploadDocumentCommand(
    string FileName,
    string ContentType,
    long SizeBytes,
    Stream Content,
    string CorrelationId) : ICommand<UploadDocumentResponse>;
