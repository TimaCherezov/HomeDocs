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

    [MapProperty(nameof(Document.Id), nameof(DocumentUploadedEvent.DocumentId))]
    [MapperIgnoreSource(nameof(Document.Status))]
    public static partial DocumentUploadedEvent ToDocumentUploadedEvent(Document document);
}
