namespace Documents.Application.Features.DeleteDocument;

public sealed record DocumentDeletedEvent(
    Guid DocumentId,
    string StorageKey,
    string FileName)
{
    public const string EventType = "DocumentDeleted";
    public const int SchemaVersion = 1;
}
