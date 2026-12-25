using Knowledge.Application.Abstractions;
using Knowledge.Application.Features.IndexDocument;
using Knowledge.Domain.Abstractions;
using Knowledge.Domain.Indexing;
using NSubstitute;

namespace Knowledge.UnitTests;

public sealed class IndexDocumentHandlerTests
{
    private static readonly ProcessedEvent Source = new(Guid.NewGuid(), Guid.NewGuid(), 1, 42);
    private readonly IndexDocumentCommand _command = new(Source, "documents/example", "application/pdf");

    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IProcessedEventRepository _inbox = Substitute.For<IProcessedEventRepository>();
    private readonly IDocumentContentReader _reader = Substitute.For<IDocumentContentReader>();
    private readonly IDocumentTextExtractor _extractor = Substitute.For<IDocumentTextExtractor>();
    private readonly IEmbeddingGenerator _embeddings = Substitute.For<IEmbeddingGenerator>();
    private readonly IndexDocumentHandler _handler;

    public IndexDocumentHandlerTests()
    {
        _unitOfWork.ProcessedEvents.Returns(_inbox);
        _handler = new IndexDocumentHandler(
            _unitOfWork, _reader, _extractor, new DocumentChunker(new ChunkingOptions()), _embeddings);
    }

    [Fact]
    public async Task Handle_SkipsAlreadyAppliedEventBeforeReadingStorage()
    {
        _inbox.HasAppliedAsync(Source, default).Returns(Task.FromResult(true));

        Assert.Null(await _handler.Handle(_command, default));

        await _reader.DidNotReceiveWithAnyArgs().ReadAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveIndexAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_SavesChunksWithLocationsAndInboxInOneCall()
    {
        var firstLocation = new DocumentLocation(2, null, null);
        var secondLocation = new DocumentLocation(3, null, null);
        SetText(new LocatedText("One", firstLocation), new LocatedText("Two", secondLocation));
        var vector = Enumerable.Repeat(1f, DocumentChunk.EmbeddingDimensions).ToArray();
        _embeddings.GenerateAsync(Arg.Any<string>(), default)
            .Returns(Task.FromResult(IndexingResult<float[]>.Success(vector)));

        Assert.Null(await _handler.Handle(_command, default));

        await _unitOfWork.Received(1).SaveIndexAsync(Source, Arg.Is<IReadOnlyList<DocumentChunk>>(chunks =>
            chunks.Count == 2
            && chunks[0].DocumentId == Source.DocumentId
            && chunks[0].ChunkIndex == 0
            && chunks[0].Content == "One"
            && chunks[0].Location == firstLocation
            && chunks[1].ChunkIndex == 1
            && chunks[1].Content == "Two"
            && chunks[1].Location == secondLocation
            && chunks[1].Embedding == vector), default);
    }

    [Fact]
    public async Task Handle_DoesNotSavePartialIndexWhenAnEmbeddingFails()
    {
        var location = new DocumentLocation(1, null, null);
        SetText(new LocatedText("Good", location), new LocatedText("Unavailable", location));
        _embeddings.GenerateAsync("Good", default)
            .Returns(Task.FromResult(IndexingResult<float[]>.Success(new float[DocumentChunk.EmbeddingDimensions])));
        _embeddings.GenerateAsync("Unavailable", default)
            .Returns(Task.FromResult(IndexingResult<float[]>.Failure("embedding_service_unavailable", true)));

        Assert.Equal(new IndexingError("embedding_service_unavailable", true), await _handler.Handle(_command, default));

        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveIndexAsync(default!, default!, default);

        _embeddings.GenerateAsync("Unavailable", default)
            .Returns(Task.FromResult(IndexingResult<float[]>.Success(new float[DocumentChunk.EmbeddingDimensions])));
        Assert.Null(await _handler.Handle(_command, default));
        await _embeddings.Received(1).GenerateAsync("Good", default);
    }

    [Fact]
    public async Task Handle_RejectsDocumentWithoutExtractableText()
    {
        SetText(new LocatedText("  ", new DocumentLocation(1, null, null)));

        Assert.Equal(new IndexingError("document_no_text"), await _handler.Handle(_command, default));

        await _embeddings.DidNotReceiveWithAnyArgs().GenerateAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveIndexAsync(default!, default!, default);
    }

    private void SetText(params LocatedText[] fragments)
    {
        byte[] content = [1, 2, 3];
        _reader.ReadAsync(_command.StorageKey, default)
            .Returns(Task.FromResult(IndexingResult<byte[]>.Success(content)));
        _extractor.ExtractAsync(content, _command.ContentType, default)
            .Returns(Task.FromResult(IndexingResult<IReadOnlyList<LocatedText>>.Success(fragments)));
    }
}
