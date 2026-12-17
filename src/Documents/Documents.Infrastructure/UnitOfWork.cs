using Documents.Domain.Abstractions;
using Documents.Infrastructure.Persistence;
using Documents.Infrastructure.Repositories;

namespace Documents.Infrastructure;

internal sealed class UnitOfWork(DocumentsDbContext dbContext) : IUnitOfWork
{
    public IDocumentRepository Documents { get; } = new DocumentRepository(dbContext);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
