namespace Knowledge.Application.Abstractions;

public interface IDocumentTextExtractor
{
    IReadOnlyList<LocatedText> Extract(
        byte[] content,
        string contentType,
        CancellationToken cancellationToken);
}
