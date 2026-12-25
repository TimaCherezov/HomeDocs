namespace Knowledge.Application.Abstractions;

public interface IDocumentTextExtractor
{
    Task<IndexingResult<IReadOnlyList<LocatedText>>> ExtractAsync(
        byte[] content,
        string contentType,
        CancellationToken cancellationToken);
}
