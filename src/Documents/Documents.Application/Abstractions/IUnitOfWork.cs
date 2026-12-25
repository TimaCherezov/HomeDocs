using Documents.Domain.Abstractions;

namespace Documents.Application.Abstractions;

public interface IUnitOfWork
{
    IDocumentRepository Documents { get; }

    IOutboxRepository Outbox { get; }

    IPendingStorageDeletionRepository PendingStorageDeletions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
