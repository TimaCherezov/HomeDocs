using Documents.Domain.Documents;
using Riok.Mapperly.Abstractions;

namespace Documents.Application.Features.GetDocuments;

[Mapper(EnumNamingStrategy = EnumNamingStrategy.CamelCase)]
public static partial class GetDocumentsMapper
{
    [MapperIgnoreSource(nameof(Document.StorageKey))]
    public static partial GetDocumentsResponse ToResponse(Document document);
}
