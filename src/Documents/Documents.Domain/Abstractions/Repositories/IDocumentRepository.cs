using Documents.Domain.Documents;

namespace Documents.Domain.Abstractions.Repositories;

public interface IDocumentRepository
{
    void Add(Document document);

    void Remove(Document document);

    Task<Document?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Document>> ListAsync(CancellationToken cancellationToken);
}
