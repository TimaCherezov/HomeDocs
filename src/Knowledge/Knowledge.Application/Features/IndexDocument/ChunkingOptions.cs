namespace Knowledge.Application.Features.IndexDocument;

public sealed class ChunkingOptions
{
    public const string Section = "Chunking";

    public int Size { get; init; } = 1000;
    public int Overlap { get; init; } = 150;
}
