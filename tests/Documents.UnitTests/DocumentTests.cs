using Documents.Domain.Documents;

namespace Documents.UnitTests;

public sealed class DocumentTests
{
    [Fact]
    public void Create_SetsStorageKey()
    {
        var document = Document.Create(
            "manual.pdf",
            "application/pdf",
            100,
            "documents/abc",
            DateTimeOffset.UtcNow);

        Assert.Equal("documents/abc", document.StorageKey);
        Assert.Equal(DocumentStatus.Queued, document.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsEmptyStorageKey(string? storageKey)
    {
        var exception = Assert.Throws<InvalidDocumentException>(() =>
            Document.Create(
                "manual.pdf",
                "application/pdf",
                100,
                storageKey!,
                DateTimeOffset.UtcNow));

        Assert.Equal(InvalidDocumentException.InvalidStorageKeyCode, exception.Code);
    }

    [Fact]
    public void Create_RejectsTooLongStorageKey()
    {
        var storageKey = new string('a', Document.MaxStorageKeyLength + 1);

        var exception = Assert.Throws<InvalidDocumentException>(() =>
            Document.Create(
                "manual.pdf",
                "application/pdf",
                100,
                storageKey,
                DateTimeOffset.UtcNow));

        Assert.Equal(InvalidDocumentException.InvalidStorageKeyCode, exception.Code);
    }

    [Fact]
    public void Create_TrimsStorageKey()
    {
        var document = Document.Create(
            "manual.pdf",
            "application/pdf",
            100,
            "  documents/abc  ",
            DateTimeOffset.UtcNow);

        Assert.Equal("documents/abc", document.StorageKey);
    }
}
