using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Knowledge.Application.Abstractions;
using Knowledge.Domain.Indexing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace Knowledge.Infrastructure.Extraction;

internal sealed class DocumentTextExtractor
{
    private const int MaxPages = 2000;
    private const int MaxExtractedCharacters = 2_000_000;

    internal const string Pdf = "application/pdf";
    internal const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public IndexingResult<IReadOnlyList<LocatedText>> Extract(
        byte[] content,
        string contentType,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            if (string.Equals(contentType, Pdf, StringComparison.OrdinalIgnoreCase))
            {
                return ExtractPdf(content, cancellationToken);
            }

            if (string.Equals(contentType, Docx, StringComparison.OrdinalIgnoreCase))
            {
                return ExtractDocx(content, cancellationToken);
            }

            return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_type_unsupported");
        }
        catch (PdfDocumentEncryptedException)
        {
            return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_encrypted");
        }
        catch (Exception exception) when (exception is PdfDocumentFormatException or OpenXmlPackageException
            or IOException or XmlException or ArgumentException or FormatException or InvalidOperationException
            or NotSupportedException or IndexOutOfRangeException or OverflowException)
        {
            return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_invalid");
        }
    }

    private static IndexingResult<IReadOnlyList<LocatedText>> ExtractPdf(
        byte[] content,
        CancellationToken cancellationToken)
    {
        using var document = PdfDocument.Open(content, ParsingOptions.LenientParsingOff);
        if (document.IsEncrypted)
        {
            return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_encrypted");
        }

        if (document.NumberOfPages > MaxPages)
        {
            return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_too_many_pages");
        }

        var totalCharacters = 0;
        var fragments = new List<LocatedText>();
        for (var pageNumber = 1; pageNumber <= document.NumberOfPages; pageNumber++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = document.GetPage(pageNumber);
            var text = ContentOrderTextExtractor.GetText(page, addDoubleNewline: true);
            totalCharacters += text.Length;
            if (totalCharacters > MaxExtractedCharacters)
            {
                return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_text_too_large");
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                fragments.Add(new LocatedText(text, new DocumentLocation(pageNumber, null, null)));
            }
        }

        return IndexingResult<IReadOnlyList<LocatedText>>.Success(fragments);
    }

    private static IndexingResult<IReadOnlyList<LocatedText>> ExtractDocx(
        byte[] content,
        CancellationToken cancellationToken)
    {
        ReadOnlySpan<byte> oleHeader = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
        if (content.AsSpan().StartsWith(oleHeader))
        {
            return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_invalid_or_encrypted");
        }

        using var stream = new MemoryStream(content, writable: false);
        using var document = WordprocessingDocument.Open(
            stream, isEditable: false, new OpenSettings { MaxCharactersInPart = 16_000_000 });
        if (document.MainDocumentPart?.Document?.Body is not { } body)
        {
            return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_invalid");
        }

        var hasSections = body.Elements<SectionProperties>().Any() || body.Descendants<ParagraphProperties>()
            .Any(properties => properties.GetFirstChild<SectionProperties>() is not null);
        var paragraphNumber = 0;
        var sectionNumber = 1;
        var totalCharacters = 0;
        var fragments = new List<LocatedText>();

        foreach (var paragraph in body.Descendants<Paragraph>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            paragraphNumber++;
            var text = string.Concat(paragraph.Descendants().Select(element => element switch
            {
                Text run when run.Ancestors<Paragraph>().First() == paragraph => run.Text,
                TabChar tab when tab.Ancestors<Paragraph>().First() == paragraph => "\t",
                Break line when line.Ancestors<Paragraph>().First() == paragraph => "\n",
                _ => string.Empty
            }));

            totalCharacters += text.Length;
            if (totalCharacters > MaxExtractedCharacters || paragraphNumber > 100_000)
            {
                return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_text_too_large");
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                fragments.Add(new LocatedText(
                    text, new DocumentLocation(null, paragraphNumber, hasSections ? sectionNumber : null)));
            }

            if (paragraph.ParagraphProperties?.GetFirstChild<SectionProperties>() is not null)
            {
                sectionNumber++;
            }
        }

        return IndexingResult<IReadOnlyList<LocatedText>>.Success(fragments);
    }
}
