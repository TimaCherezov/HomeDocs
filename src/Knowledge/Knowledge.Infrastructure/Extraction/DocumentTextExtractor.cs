using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Knowledge.Application.Abstractions;
using Knowledge.Domain.Indexing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Knowledge.Infrastructure.Extraction;

internal sealed class DocumentTextExtractor : IDocumentTextExtractor
{
    private const int MaxPages = 2000;
    private const int MaxExtractedCharacters = 2_000_000;

    internal const string Pdf = "application/pdf";
    internal const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public IReadOnlyList<LocatedText> Extract(
        byte[] content,
        string contentType,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.Equals(contentType, Pdf, StringComparison.OrdinalIgnoreCase))
        {
            return ExtractPdf(content, cancellationToken);
        }

        if (string.Equals(contentType, Docx, StringComparison.OrdinalIgnoreCase))
        {
            return ExtractDocx(content, cancellationToken);
        }

        throw new NotSupportedException("Only PDF and DOCX documents are supported.");
    }

    private static IReadOnlyList<LocatedText> ExtractPdf(
        byte[] content,
        CancellationToken cancellationToken)
    {
        using var document = PdfDocument.Open(content, ParsingOptions.LenientParsingOff);
        if (document.IsEncrypted)
        {
            throw new InvalidDataException("Encrypted PDFs are not supported.");
        }

        if (document.NumberOfPages > MaxPages)
        {
            throw new InvalidDataException("PDF exceeds the page limit.");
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
                throw new InvalidDataException("PDF exceeds the extracted text limit.");
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                fragments.Add(new LocatedText(text, new DocumentLocation(pageNumber, null, null)));
            }
        }

        return fragments;
    }

    private static IReadOnlyList<LocatedText> ExtractDocx(
        byte[] content,
        CancellationToken cancellationToken)
    {
        ReadOnlySpan<byte> oleHeader = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
        if (content.AsSpan().StartsWith(oleHeader))
        {
            throw new InvalidDataException("The DOCX file is invalid or encrypted.");
        }

        using var stream = new MemoryStream(content, writable: false);
        using var document = WordprocessingDocument.Open(
            stream, isEditable: false, new OpenSettings { MaxCharactersInPart = 16_000_000 });
        if (document.MainDocumentPart?.Document?.Body is not { } body)
        {
            throw new InvalidDataException("The DOCX file has no document body.");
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
                throw new InvalidDataException("DOCX exceeds the text extraction limits.");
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

        return fragments;
    }
}
