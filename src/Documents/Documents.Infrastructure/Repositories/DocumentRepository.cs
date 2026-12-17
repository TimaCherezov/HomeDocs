using Documents.Domain.Abstractions;
using Documents.Domain.Documents;
using Documents.Infrastructure.Persistence;

namespace Documents.Infrastructure.Repositories;

internal sealed class DocumentRepository(DocumentsDbContext dbContext)
    : IDocumentRepository
{
    public void Add(Document document)
    {
        dbContext.Documents.Add(document);
    }
}
