using Documents.Domain.Documents;
using Riok.Mapperly.Abstractions;

namespace Documents.Application.Features.UploadDocument;

[Mapper(EnumNamingStrategy = EnumNamingStrategy.CamelCase)]
public static partial class UploadDocumentMapper
{
    [MapperIgnoreSource(nameof(Document.ContentType))]
    [MapperIgnoreSource(nameof(Document.SizeBytes))]
    [MapperIgnoreSource(nameof(Document.StorageKey))]
    public static partial UploadDocumentResponse ToResponse(Document document);
}
