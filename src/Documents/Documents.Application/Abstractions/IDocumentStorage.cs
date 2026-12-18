namespace Documents.Application.Abstractions;

public interface IDocumentStorage
{
    Task SaveAsync(
        string storageKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken);

    Task<Stream> DownloadAsync(
        string storageKey,
        CancellationToken cancellationToken);

    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);
}
