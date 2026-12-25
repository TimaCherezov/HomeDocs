using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Documents.Infrastructure.Persistence.Configurations;

internal sealed class PendingStorageDeletionConfiguration : IEntityTypeConfiguration<PendingStorageDeletion>
{
    public void Configure(EntityTypeBuilder<PendingStorageDeletion> builder)
    {
        builder.ToTable("pending_storage_deletions");
        builder.HasKey(deletion => deletion.StorageKey);
        builder.HasIndex(deletion => deletion.NextAttemptAt);
    }
}
