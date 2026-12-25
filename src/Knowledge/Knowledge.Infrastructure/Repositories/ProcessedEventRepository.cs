using System.Linq.Expressions;
using Knowledge.Domain.Abstractions;
using Knowledge.Domain.Indexing;
using Knowledge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Knowledge.Infrastructure.Repositories;

internal sealed class ProcessedEventRepository(KnowledgeDbContext dbContext) : IProcessedEventRepository
{
    public Task<bool> HasAppliedAsync(ProcessedEvent source, CancellationToken cancellationToken) =>
        dbContext.ProcessedEvents.AsNoTracking().AnyAsync(AppliedTo(source), cancellationToken);

    // Within a stream, a former partition owner cannot overwrite a newer index.
    // A deletion is final across streams because Documents never reuses a DocumentId.
    internal static Expression<Func<ProcessedEvent, bool>> AppliedTo(ProcessedEvent source) => message =>
        message.EventId == source.EventId
        || message.DocumentId == source.DocumentId
            && (message.IsDeletion
                || !source.IsDeletion
                    && message.Topic == source.Topic
                    && message.SourceEpoch == source.SourceEpoch
                    && message.Partition == source.Partition
                    && message.Offset >= source.Offset);

    public void Add(ProcessedEvent source) => dbContext.ProcessedEvents.Add(source);
}
