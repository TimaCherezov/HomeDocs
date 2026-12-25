using Knowledge.Domain.Indexing;
using Knowledge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Pgvector;

namespace Knowledge.Infrastructure.Repositories;

internal sealed class DocumentChunkRepository(KnowledgeDbContext dbContext)
{
    public async Task ReplaceAsync(
        Guid documentId,
        IReadOnlyList<DocumentChunk> chunks,
        CancellationToken cancellationToken)
    {
        await dbContext.DocumentChunks
            .Where(chunk => chunk.DocumentId == documentId)
            .ExecuteDeleteAsync(cancellationToken);

        dbContext.DocumentChunks.AddRange(chunks.Select(chunk => new DocumentChunkRow(
            chunk.Id,
            chunk.DocumentId,
            chunk.ChunkIndex,
            chunk.Content,
            chunk.Location.PageNumber,
            chunk.Location.ParagraphNumber,
            chunk.Location.SectionNumber,
            chunk.Location.EndParagraphNumber,
            new Vector(chunk.Embedding))));
    }
}
