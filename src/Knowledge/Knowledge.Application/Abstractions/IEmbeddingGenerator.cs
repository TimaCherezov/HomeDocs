namespace Knowledge.Application.Abstractions;

public interface IEmbeddingGenerator
{
    Task<IndexingResult<float[]>> GenerateAsync(string text, CancellationToken cancellationToken);
}
