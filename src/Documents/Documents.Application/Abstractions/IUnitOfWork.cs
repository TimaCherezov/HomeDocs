using Documents.Domain.Abstractions;

namespace Documents.Application.Abstractions;

public interface IUnitOfWork
{
    IDocumentRepository Documents { get; }

    IOutboxRepository Outbox { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
