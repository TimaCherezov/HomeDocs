using Documents.Application.Abstractions;
using Documents.Infrastructure.Persistence;

namespace Documents.Infrastructure.Repositories;

internal sealed class PendingStorageDeletionRepository(DocumentsDbContext dbContext)
    : IPendingStorageDeletionRepository
{
    public void Add(string storageKey)
    {
        dbContext.PendingStorageDeletions.Add(new PendingStorageDeletion(storageKey, DateTimeOffset.UtcNow));
    }
}
