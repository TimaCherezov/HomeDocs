using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Knowledge.Domain.Indexing;
using Knowledge.Infrastructure.Extraction;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using PdfPageSize = UglyToad.PdfPig.Content.PageSize;

namespace Knowledge.UnitTests;

public sealed class DocumentTextExtractorTests
{
    [Fact]
    public void Extract_PdfPreservesThePageNumberEvenAfterAnEmptyPage()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(PdfPageSize.A4);
        builder.AddPage(PdfPageSize.A4).AddText("Example text", 12, new PdfPoint(50, 700), font);

        var result = new DocumentTextExtractor().Extract(builder.Build(), DocumentTextExtractor.Pdf, default);

        Assert.Null(result.Error);
        Assert.NotNull(result.Value);
        var fragment = Assert.Single(result.Value);
        Assert.Equal("Example text", fragment.Text.Trim());
        Assert.Equal(new DocumentLocation(2, null, null), fragment.Location);
    }

    [Fact]
    public void Extract_DocxPreservesParagraphAndSectionNumbers()
    {
        using var buffer = new MemoryStream();
        using (var document = WordprocessingDocument.Create(buffer, WordprocessingDocumentType.Document))
        {
            var part = document.AddMainDocumentPart();
            part.Document = new Document(new Body(
                new Paragraph(new ParagraphProperties(new SectionProperties()), new Run(new Text("First"))),
                new Paragraph(),
                new Paragraph(new Run(new Text("Third"))),
                new SectionProperties()));
            part.Document.Save();
        }

        var result = new DocumentTextExtractor().Extract(buffer.ToArray(), DocumentTextExtractor.Docx, default);

        Assert.Null(result.Error);
        Assert.NotNull(result.Value);
        Assert.Collection(result.Value,
            first => Assert.Equal(new DocumentLocation(null, 1, 1), first.Location),
            third => Assert.Equal(new DocumentLocation(null, 3, 2), third.Location));
    }

    [Fact]
    public void Extract_RejectsCorruptDocx()
    {
        var result = new DocumentTextExtractor().Extract([1, 2, 3], DocumentTextExtractor.Docx, default);

        Assert.Equal("document_invalid", result.Error?.Code);
        Assert.False(result.Error?.IsTransient);
    }
}
