using Documents.Application.Abstractions;
using Documents.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Documents.Infrastructure.Storage;

internal sealed class StorageDeletionWorker(
    IServiceScopeFactory scopeFactory, ILogger<StorageDeletionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            try
            {
                await DeletePendingAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Could not process pending S3 deletions, error {ErrorType}",
                    exception.GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DeletePendingAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DocumentsDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IDocumentStorage>();
        var now = DateTimeOffset.UtcNow;
        var pending = await db.PendingStorageDeletions.AsNoTracking()
            .Where(item => item.NextAttemptAt <= now)
            .OrderBy(item => item.NextAttemptAt)
            .Take(20)
            .ToListAsync(stoppingToken);

        foreach (var item in pending)
        {
            stoppingToken.ThrowIfCancellationRequested();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var deletion = db.PendingStorageDeletions.Where(row => row.StorageKey == item.StorageKey);

            try
            {
                // Storage keys are never reused, so retries and competing workers can safely delete again.
                await storage.DeleteAsync(item.StorageKey, timeout.Token);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Pending S3 object deletion will retry after {ErrorType}",
                    exception.GetType().Name);
                var retryAt = DateTimeOffset.UtcNow.AddSeconds(30);
                await deletion.ExecuteUpdateAsync(
                    setters => setters.SetProperty(row => row.NextAttemptAt, retryAt), stoppingToken);
                continue;
            }

            await deletion.ExecuteDeleteAsync(stoppingToken);
        }
    }
}
