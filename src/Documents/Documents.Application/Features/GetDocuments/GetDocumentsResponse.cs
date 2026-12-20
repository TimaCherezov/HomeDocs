namespace Documents.Application.Features.GetDocuments;

public sealed record GetDocumentsResponse(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Status,
    DateTimeOffset CreatedAt);
