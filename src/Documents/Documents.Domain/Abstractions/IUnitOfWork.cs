namespace Documents.Domain.Abstractions;

public interface IUnitOfWork
{
    IDocumentRepository Documents { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
