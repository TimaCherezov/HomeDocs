namespace Documents.Application.Features.DownloadDocument;

public sealed record DownloadDocumentResponse(
    string FileName,
    string ContentType,
    Stream Content);
