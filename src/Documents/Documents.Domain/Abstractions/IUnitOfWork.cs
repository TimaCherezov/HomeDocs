using Documents.Domain.Abstractions.Repositories;

namespace Documents.Domain.Abstractions;

public interface IUnitOfWork
{
    IDocumentRepository Documents { get; }

    IOutboxRepository Outbox { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
