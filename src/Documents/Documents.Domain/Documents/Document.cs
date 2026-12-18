namespace Documents.Domain.Documents;

public sealed class Document
{
    public const int MaxStorageKeyLength = 255;

    public Guid Id { get; private set; }

    public string FileName { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long SizeBytes { get; private set; }

    public string StorageKey { get; private set; } = null!;

    public DocumentStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private Document()
    {
    }

    public static Document Create(
        string fileName,
        string contentType,
        long sizeBytes,
        string storageKey,
        DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new InvalidDocumentException(InvalidDocumentException.FileNameRequiredCode);
        }

        var normalizedFileName = Path.GetFileName(fileName).Trim();

        if (normalizedFileName.Length == 0)
        {
            throw new InvalidDocumentException(InvalidDocumentException.FileNameRequiredCode);
        }

        if (normalizedFileName.Length > DocumentFileRules.MaxFileNameLength)
        {
            throw new InvalidDocumentException(InvalidDocumentException.FileNameTooLongCode);
        }

        if (!DocumentFileRules.IsAllowedFile(normalizedFileName, contentType))
        {
            throw new InvalidDocumentException(InvalidDocumentException.UnsupportedFormatCode);
        }

        if (sizeBytes <= 0 || sizeBytes > DocumentFileRules.MaxSizeBytes)
        {
            throw new InvalidDocumentException(InvalidDocumentException.InvalidSizeCode);
        }

        if (string.IsNullOrWhiteSpace(storageKey))
        {
            throw new InvalidDocumentException(InvalidDocumentException.InvalidStorageKeyCode);
        }

        var normalizedStorageKey = storageKey.Trim();

        if (normalizedStorageKey.Length > MaxStorageKeyLength)
        {
            throw new InvalidDocumentException(InvalidDocumentException.InvalidStorageKeyCode);
        }

        return new Document
        {
            Id = Guid.CreateVersion7(),
            FileName = normalizedFileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            StorageKey = normalizedStorageKey,
            Status = DocumentStatus.Queued,
            CreatedAt = createdAt.ToUniversalTime()
        };
    }
}
