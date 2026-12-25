using Knowledge.Application.Abstractions;
using Knowledge.Domain.Indexing;
using Mediator;

namespace Knowledge.Application.Features.IndexDocument;

public sealed class IndexDocumentHandler(
    IUnitOfWork unitOfWork,
    IDocumentContentReader reader,
    IDocumentTextExtractor extractor,
    DocumentChunker chunker,
    IEmbeddingGenerator embeddings) : ICommandHandler<IndexDocumentCommand, IndexingError?>
{
    internal const int MaxChunks = 2000;

    public async ValueTask<IndexingError?> Handle(IndexDocumentCommand command, CancellationToken cancellationToken)
    {
        if (await unitOfWork.ProcessedEvents.HasAppliedAsync(command.Source, cancellationToken))
        {
            return null;
        }

        var original = await reader.ReadAsync(command.StorageKey, cancellationToken);
        if (original.Value is not { } content)
        {
            return original.Error;
        }

        var extracted = await extractor.ExtractAsync(content, command.ContentType, cancellationToken);
        if (extracted.Value is not { } fragments)
        {
            return extracted.Error;
        }

        var split = chunker.Split(fragments, cancellationToken).Take(MaxChunks + 1).ToArray();
        if (split.Length > MaxChunks)
        {
            return new IndexingError("document_too_many_chunks");
        }

        var chunks = new List<DocumentChunk>(split.Length);
        foreach (var chunk in split)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!command.GeneratedEmbeddings.TryGetValue(chunk.Text, out var embedding))
            {
                var generated = await embeddings.GenerateAsync(chunk.Text, cancellationToken);
                if (generated.Value is not { } vector)
                {
                    return generated.Error;
                }

                embedding = vector;
                command.GeneratedEmbeddings.Add(chunk.Text, vector);
            }

            chunks.Add(new DocumentChunk(
                command.Source.DocumentId,
                chunks.Count,
                chunk.Text,
                chunk.Location,
                embedding));
        }

        if (chunks.Count == 0)
        {
            return new IndexingError("document_no_text");
        }

        await unitOfWork.SaveIndexAsync(command.Source, chunks, cancellationToken);
        return null;
    }
}
