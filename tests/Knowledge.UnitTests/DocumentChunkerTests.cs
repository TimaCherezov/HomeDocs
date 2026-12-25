using Knowledge.Application.Abstractions;
using Knowledge.Application.Features.IndexDocument;
using Knowledge.Domain.Indexing;

namespace Knowledge.UnitTests;

public sealed class DocumentChunkerTests
{
    [Fact]
    public void Split_PrefersSentenceBoundaryAndPreservesLocation()
    {
        var location = new DocumentLocation(5, null, null);
        var chunker = new DocumentChunker(new ChunkingOptions { Size = 34, Overlap = 6 });
        LocatedText[] input =
        [
            new("First sentence ends. Second sentence keeps going.", location),
            new(" \t ", new DocumentLocation(6, null, null))
        ];

        var chunks = chunker.Split(input, default).ToArray();

        Assert.Equal("First sentence ends.", chunks[0].Text);
        Assert.EndsWith("Second sentence keeps going.", chunks[^1].Text);
        Assert.All(chunks, chunk =>
        {
            Assert.Equal(location, chunk.Location);
            Assert.InRange(chunk.Text.Length, 1, 34);
        });
        Assert.Equal(chunks, chunker.Split(input, default).ToArray());
    }

    [Fact]
    public void Split_GroupsShortParagraphsAndPreservesLocationRange()
    {
        var chunker = new DocumentChunker(new ChunkingOptions());
        var chunks = chunker.Split([
            new LocatedText("One", new DocumentLocation(null, 1, 1)),
            new LocatedText("Two", new DocumentLocation(null, 3, 1)),
            new LocatedText("Three", new DocumentLocation(null, 4, 2))
        ], default).ToArray();

        Assert.Equal(2, chunks.Length);
        Assert.Equal("One\nTwo", chunks[0].Text);
        Assert.Equal(new DocumentLocation(null, 1, 1, 3), chunks[0].Location);
        Assert.Equal(new DocumentLocation(null, 4, 2), chunks[1].Location);
    }

    [Fact]
    public void Split_DoesNotSplitSurrogatePairs()
    {
        var chunker = new DocumentChunker(new ChunkingOptions { Size = 17, Overlap = 5 });
        var fragment = new LocatedText(new string('a', 16) + "🙂" + new string('b', 20),
            new DocumentLocation(null, 2, 1));

        var chunks = chunker.Split([fragment], default).ToArray();

        Assert.Contains(chunks, chunk => chunk.Text.Contains("🙂", StringComparison.Ordinal));
        Assert.All(chunks, chunk =>
        {
            Assert.False(char.IsLowSurrogate(chunk.Text[0]));
            Assert.False(char.IsHighSurrogate(chunk.Text[^1]));
        });
    }
}
