using Pgvector;

namespace Knowledge.Infrastructure.Persistence;

internal sealed record DocumentChunkRow(
    Guid Id,
    Guid DocumentId,
    int ChunkIndex,
    string Content,
    int? PageNumber,
    int? ParagraphNumber,
    int? SectionNumber,
    int? EndParagraphNumber,
    Vector Embedding);
