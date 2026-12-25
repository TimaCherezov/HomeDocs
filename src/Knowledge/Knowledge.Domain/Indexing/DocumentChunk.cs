namespace Knowledge.Domain.Indexing;

public sealed class DocumentChunk(
    Guid documentId,
    int chunkIndex,
    string content,
    DocumentLocation location,
    float[] embedding)
{
    public const int EmbeddingDimensions = 256;

    public Guid Id { get; } = Guid.CreateVersion7();
    public Guid DocumentId { get; } = documentId;
    public int ChunkIndex { get; } = chunkIndex;
    public string Content { get; } = content;
    public DocumentLocation Location { get; } = location;
    public float[] Embedding { get; } = embedding;
}
