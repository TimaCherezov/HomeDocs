using Documents.Domain.Documents;

namespace Documents.UnitTests;

public sealed class DocumentFileRulesTests
{
    [Theory]
    [InlineData("manual.pdf", "application/pdf", true)]
    [InlineData("MANUAL.PDF", "application/pdf", true)]
    [InlineData("contract.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", true)]
    [InlineData("manual.pdf", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", false)]
    [InlineData("archive.zip", "application/pdf", false)]
    public void IsAllowedFile_RequiresSupportedExtensionAndMatchingContentType(
        string fileName,
        string contentType,
        bool expected)
    {
        Assert.Equal(expected, DocumentFileRules.IsAllowedFile(fileName, contentType));
    }
}
