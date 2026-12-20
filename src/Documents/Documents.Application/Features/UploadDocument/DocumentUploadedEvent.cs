namespace Documents.Application.Features.UploadDocument;

public sealed record DocumentUploadedEvent(
    Guid DocumentId,
    string StorageKey,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedAt)
{
    public const string EventType = "DocumentUploaded";
    public const int SchemaVersion = 1;
}
