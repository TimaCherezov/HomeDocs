using Knowledge.Application.Abstractions;
using Knowledge.Domain.Abstractions;
using Knowledge.Domain.Indexing;
using Knowledge.Infrastructure.Persistence;
using Knowledge.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Knowledge.Infrastructure;

internal sealed class UnitOfWork(KnowledgeDbContext dbContext) : IUnitOfWork
{
    private readonly ProcessedEventRepository _processedEvents = new(dbContext);
    private readonly DocumentChunkRepository _documentChunks = new(dbContext);

    public IProcessedEventRepository ProcessedEvents => _processedEvents;

    public async Task<bool> ConfirmIndexAsync(ProcessedEvent source, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        // Wait for a prior transaction to resolve before classifying its commit as unsuccessful.
        await LockDocumentAsync(source.DocumentId, cancellationToken);
        return await _processedEvents.HasAppliedAsync(source, cancellationToken);
    }

    public async Task SaveIndexAsync(
        ProcessedEvent source,
        IReadOnlyList<DocumentChunk> chunks,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await LockDocumentAsync(source.DocumentId, cancellationToken);

        if (await _processedEvents.HasAppliedAsync(source, cancellationToken))
        {
            return;
        }

        await _documentChunks.ReplaceAsync(source.DocumentId, chunks, cancellationToken);
        _processedEvents.Add(source);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private Task LockDocumentAsync(Guid documentId, CancellationToken cancellationToken) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({documentId.ToString("D")}, 0))",
            cancellationToken);
}
