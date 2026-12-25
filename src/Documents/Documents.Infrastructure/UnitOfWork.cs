using Documents.Domain.Abstractions;
using Documents.Domain.Abstractions.Repositories;
using Documents.Infrastructure.Persistence;
using Documents.Infrastructure.Repositories;

namespace Documents.Infrastructure;

internal sealed class UnitOfWork(DocumentsDbContext dbContext) : IUnitOfWork
{
    public IDocumentRepository Documents { get; } = new DocumentRepository(dbContext);

    public IOutboxRepository Outbox { get; } = new OutboxRepository(dbContext);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
