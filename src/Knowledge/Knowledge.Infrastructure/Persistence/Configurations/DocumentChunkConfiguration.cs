using Knowledge.Domain.Indexing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Knowledge.Infrastructure.Persistence.Configurations;

internal sealed class DocumentChunkConfiguration : IEntityTypeConfiguration<DocumentChunkRow>
{
    public void Configure(EntityTypeBuilder<DocumentChunkRow> builder)
    {
        builder.ToTable("document_chunks");
        builder.HasKey(chunk => chunk.Id);
        builder.Property(chunk => chunk.Id).ValueGeneratedNever();
        builder.Property(chunk => chunk.Embedding)
            .HasColumnType($"vector({DocumentChunk.EmbeddingDimensions})")
            .IsRequired();
        builder.HasIndex(chunk => new { chunk.DocumentId, chunk.ChunkIndex }).IsUnique();
    }
}
