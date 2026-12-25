namespace Knowledge.Application.Abstractions;

public interface IDocumentContentReader
{
    Task<byte[]> ReadAsync(string storageKey, CancellationToken cancellationToken);
}
