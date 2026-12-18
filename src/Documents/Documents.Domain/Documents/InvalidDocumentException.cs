namespace Documents.Domain.Documents;

public sealed class InvalidDocumentException(string code) : Exception(code)
{
    public const string FileNameRequiredCode = "documents.file_name_required";
    public const string FileNameTooLongCode = "documents.file_name_too_long";
    public const string UnsupportedFormatCode = "documents.unsupported_format";
    public const string InvalidSizeCode = "documents.invalid_size";
    public const string InvalidStorageKeyCode = "documents.invalid_storage_key";

    public string Code { get; } = code;
}
