namespace Documents.Domain.Documents;

public static class DocumentFileRules
{
    public const long MaxSizeBytes = 20 * 1024 * 1024;
    public const int MaxFileNameLength = 255;

    private const string PdfContentType = "application/pdf";

    private const string DocxContentType =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public static bool IsAllowedFile(string? fileName, string? contentType)
    {
        var extension = Path.GetExtension(fileName);

        return string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase)
                && string.Equals(contentType, PdfContentType, StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".docx", StringComparison.OrdinalIgnoreCase)
                && string.Equals(contentType, DocxContentType, StringComparison.OrdinalIgnoreCase);
    }

    public static bool HasValidSignature(ReadOnlySpan<byte> header, string? contentType)
    {
        if (string.Equals(contentType, PdfContentType, StringComparison.OrdinalIgnoreCase))
        {
            return header.StartsWith("%PDF-"u8);
        }

        if (string.Equals(contentType, DocxContentType, StringComparison.OrdinalIgnoreCase))
        {
            ReadOnlySpan<byte> zipHeader = [0x50, 0x4B, 0x03, 0x04];
            return header.StartsWith(zipHeader);
        }

        return false;
    }
}
