namespace Documents.Api.Contracts;

public sealed class UploadDocumentRequest
{
    public IFormFile File { get; init; } = null!;
}
