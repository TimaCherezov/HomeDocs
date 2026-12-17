using Documents.Domain.Documents;

namespace Documents.Domain.Abstractions;

public interface IDocumentRepository
{
    void Add(Document document);
}
