namespace Knowledge.Application.Abstractions;

public interface IDocumentContentReader
{
    Task<IndexingResult<byte[]>> ReadAsync(string storageKey, CancellationToken cancellationToken);
}
