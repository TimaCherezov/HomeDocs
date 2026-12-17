namespace Documents.Application.Features.UploadDocument;

public sealed record UploadDocumentResponse(
    Guid Id,
    string FileName,
    string Status,
    DateTimeOffset CreatedAt);
