using Knowledge.Domain.Indexing;
using Knowledge.Infrastructure.Repositories;

namespace Knowledge.UnitTests;

public sealed class ProcessedEventRepositoryTests
{
    private static readonly Guid DocumentId = Guid.NewGuid();

    [Fact]
    public void AppliedTo_UsesOffsetOnlyWithinSameStreamGenerationAndPartition()
    {
        var existing = new ProcessedEvent(Guid.NewGuid(), DocumentId, 0, 500);
        var next = new ProcessedEvent(Guid.NewGuid(), DocumentId, 0, 12);
        Assert.True(ProcessedEventRepository.AppliedTo(next).Compile()(existing));
        Assert.False(ProcessedEventRepository.AppliedTo(next with { Topic = "new-topic" }).Compile()(existing));
        Assert.False(ProcessedEventRepository.AppliedTo(next with { SourceEpoch = 2 }).Compile()(existing));
        Assert.False(ProcessedEventRepository.AppliedTo(next with { Partition = 1 }).Compile()(existing));
        Assert.False(ProcessedEventRepository.AppliedTo(next with { IsDeletion = true }).Compile()(existing));
    }

    [Fact]
    public void AppliedTo_PreventsOldUploadAfterDeletionAcrossStreams()
    {
        var deleted = new ProcessedEvent(Guid.NewGuid(), DocumentId, 2, 1, "new-topic", 2, true);
        var oldUpload = new ProcessedEvent(Guid.NewGuid(), DocumentId, 0, 500);
        Assert.True(ProcessedEventRepository.AppliedTo(oldUpload).Compile()(deleted));
        Assert.False(ProcessedEventRepository.AppliedTo(oldUpload with { DocumentId = Guid.NewGuid() })
            .Compile()(deleted));
    }
}
