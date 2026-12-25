using System.Globalization;
using System.Text;
using Confluent.Kafka;
using Knowledge.Application.Abstractions;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Knowledge.Infrastructure.Messaging;

internal sealed class KafkaConsumerWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<KafkaOptions> options,
    ILogger<KafkaConsumerWorker> logger) : BackgroundService
{
    private const int MaxPollIntervalMs = 300_000;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan AttemptTimeout = TimeSpan.FromMinutes(15);
    private readonly KafkaOptions _settings = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var producer = new ProducerBuilder<byte[], byte[]>(new ProducerConfig
        {
            BootstrapServers = _settings.BootstrapServers,
            Acks = Acks.All,
            EnableIdempotence = true,
            MessageTimeoutMs = 10_000
        }).Build();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(producer, stoppingToken);
            }
            catch (KafkaException exception) when (!exception.Error.IsFatal)
            {
                logger.LogWarning("Reopening lifecycle consumer after Kafka error {Code}", exception.Error.Code);
                await Task.Delay(_settings.InitialRetryDelayMs, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError("Lifecycle consumer stopped after {ErrorType}", exception.GetType().Name);
                throw new InvalidOperationException("Lifecycle consumer stopped. Its current offset was not advanced.");
            }
        }
    }

    private async Task ConsumeAsync(IProducer<byte[], byte[]> producer, CancellationToken stoppingToken)
    {
        CancellationTokenSource? active = null;
        TopicPartition? activePartition = null;

        void Revoke(IConsumer<byte[], byte[]> _, List<TopicPartitionOffset> partitions)
        {
            if (partitions.Any(partition => partition.TopicPartition.Equals(activePartition)))
            {
                active?.Cancel();
            }
        }
        using var consumer = new ConsumerBuilder<byte[], byte[]>(new ConsumerConfig
        {
            BootstrapServers = _settings.BootstrapServers,
            GroupId = _settings.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false,
            MaxPollIntervalMs = MaxPollIntervalMs,
            SocketTimeoutMs = 10_000
        })
            .SetPartitionsRevokedHandler(Revoke)
            .SetPartitionsLostHandler(Revoke)
            .Build();

        try
        {
            consumer.Subscribe(_settings.DocumentsLifecycleTopic);
            while (!stoppingToken.IsCancellationRequested)
            {
                var message = consumer.Consume(stoppingToken);
                using var ownership = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                active = ownership;
                activePartition = message.TopicPartition;

                try
                {
                    await ConsumeRecordAsync(consumer, producer, message, ownership);
                }
                catch (OperationCanceledException) when (ownership.IsCancellationRequested
                    && !stoppingToken.IsCancellationRequested)
                {
                    logger.LogInformation("Lifecycle record cancelled after partition revocation");
                }
                finally
                {
                    active = null;
                    activePartition = null;
                }

                if (consumer.Assignment is { Count: > 0 } assigned)
                {
                    consumer.Resume(assigned);
                }
            }
        }
        finally
        {
            try
            {
                consumer.Close();
            }
            catch (KafkaException exception)
            {
                logger.LogWarning("Lifecycle consumer close failed with Kafka error {Code}", exception.Error.Code);
            }
        }
    }

    internal async Task ConsumeRecordAsync(
        IConsumer<byte[], byte[]> consumer,
        IProducer<byte[], byte[]> producer,
        ConsumeResult<byte[], byte[]> message,
        CancellationTokenSource ownership)
    {
        consumer.Pause(consumer.Assignment);
        await ProcessWhileAssignedAsync(consumer, producer, message, ownership);
        ownership.Token.ThrowIfCancellationRequested();

        // A failed commit reopens the consumer at its committed offsets.
        consumer.Commit(message);
    }

    private async Task ProcessWhileAssignedAsync(
        IConsumer<byte[], byte[]> consumer,
        IProducer<byte[], byte[]> producer,
        ConsumeResult<byte[], byte[]> message,
        CancellationTokenSource ownership)
    {
        var cancellationToken = ownership.Token;
        var processing = Task.Run(() => ProcessMessageAsync(producer, message, cancellationToken), cancellationToken);

        try
        {
            // Poll paused partitions to run rebalance callbacks during parsing, retries and DLQ publishing.
            while (!processing.IsCompleted && !cancellationToken.IsCancellationRequested)
            {
                if (consumer.Consume(PollInterval) is { } next)
                {
                    // A newly assigned partition can deliver a record before it is paused.
                    consumer.Pause([next.TopicPartition]);
                    consumer.Seek(next.TopicPartitionOffset);
                }
            }
        }
        catch
        {
            ownership.Cancel();
            try
            {
                await processing;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }

            throw;
        }

        await processing;
    }

    internal async Task ProcessMessageAsync(
        IProducer<byte[], byte[]> producer,
        ConsumeResult<byte[], byte[]> message,
        CancellationToken cancellationToken)
    {
        var lifecycle = DocumentLifecycleEvent.Parse(
            message.Message.Key, message.Message.Value, message.Partition.Value, message.Offset.Value,
            message.Topic, _settings.SourceEpoch);
        if (lifecycle.Command is not { } command)
        {
            await PublishDeadLetterAsync(producer, message, lifecycle, lifecycle.Error!, 0, cancellationToken);
            return;
        }

        var delay = _settings.InitialRetryDelayMs;
        var attempts = 0;
        var consecutiveFailures = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            attempts++;
            var error = await DispatchAsync(command, cancellationToken);
            if (error is null)
            {
                return;
            }

            consecutiveFailures++;
            if (!error.DependencyUnavailable && (!error.IsTransient || consecutiveFailures >= _settings.MaxAttempts))
            {
                var applied = await VerifyAppliedAsync(lifecycle.Source!, cancellationToken);
                if (applied == true)
                {
                    return;
                }

                if (applied == false)
                {
                    await PublishDeadLetterAsync(producer, message, lifecycle, error.Code, attempts, cancellationToken);
                    return;
                }
            }

            if (consecutiveFailures >= _settings.MaxAttempts)
            {
                delay = _settings.MaxRetryDelayMs;
            }

            var retryDelay = TimeSpan.FromMilliseconds(delay);
            if (error.RetryAfter is { } retryAfter && retryAfter > retryDelay)
            {
                retryDelay = retryAfter > TimeSpan.FromHours(1) ? TimeSpan.FromHours(1) : retryAfter;
            }

            logger.LogWarning(
                "Retrying lifecycle event {EventId}, attempt {Attempt}, reason {Code}",
                lifecycle.EventId, attempts, error.Code);
            await Task.Delay(retryDelay, cancellationToken);
            delay = _settings.NextDelay(delay);
        }
    }

    private async Task<bool?> VerifyAppliedAsync(
        Knowledge.Domain.Indexing.ProcessedEvent source,
        CancellationToken cancellationToken)
    {
        using var check = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        check.CancelAfter(TimeSpan.FromSeconds(15));

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await unitOfWork.ConfirmIndexAsync(source, check.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (NpgsqlException exception) when (exception.IsTransient)
        {
            return null;
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    private async Task<IndexingError?> DispatchAsync(
        ICommand<IndexingError?> command,
        CancellationToken cancellationToken)
    {
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(AttemptTimeout);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            return await mediator.Send(command, attempt.Token);
        }
        catch (OperationCanceledException) when (attempt.IsCancellationRequested
            && !cancellationToken.IsCancellationRequested)
        {
            return new IndexingError("indexing_timeout", IsTransient: true);
        }
        catch (Exception exception) when (exception is NpgsqlException { IsTransient: true }
            or DbUpdateException { InnerException: NpgsqlException { IsTransient: true } }
            or TimeoutException)
        {
            return new IndexingError("knowledge_db_unavailable", IsTransient: true, DependencyUnavailable: true);
        }
    }

    private async Task PublishDeadLetterAsync(
        IProducer<byte[], byte[]> producer,
        ConsumeResult<byte[], byte[]> message,
        DocumentLifecycleEvent lifecycle,
        string reason,
        int attempts,
        CancellationToken cancellationToken)
    {
        // The source coordinates stay stable if an acknowledged DLQ message must be published again.
        var deadLetter = new Message<byte[], byte[]>
        {
            Key = message.Message.Key,
            Value = message.Message.Value,
            Headers = new Headers
            {
                { "source-topic", Encoding.UTF8.GetBytes(message.Topic) },
                { "source-partition", EncodeNumber(message.Partition.Value) },
                { "source-offset", EncodeNumber(message.Offset.Value) },
                { "source-epoch", EncodeNumber(_settings.SourceEpoch) },
                { "event-id", Encoding.UTF8.GetBytes(lifecycle.EventId == Guid.Empty ? "" : lifecycle.EventId.ToString("D")) },
                { "event-type", Encoding.UTF8.GetBytes(lifecycle.EventType) },
                { "failure-reason", Encoding.UTF8.GetBytes(reason) },
                { "attempt-count", EncodeNumber(attempts) }
            }
        };

        var delay = _settings.InitialRetryDelayMs;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var result = await producer.ProduceAsync(_settings.DeadLetterTopic, deadLetter, cancellationToken);
                if (result.Status == PersistenceStatus.Persisted)
                {
                    logger.LogWarning(
                        "Moved lifecycle event {EventId} to DLQ, partition {Partition}, offset {Offset}, reason {Code}",
                        lifecycle.EventId, message.Partition.Value, message.Offset.Value, reason);
                    return;
                }

                logger.LogWarning("DLQ write not confirmed, status {Status}", result.Status);
            }
            catch (KafkaException exception) when (exception.Error.Code is ErrorCode.TopicAuthorizationFailed
                or ErrorCode.ClusterAuthorizationFailed or ErrorCode.MsgSizeTooLarge or ErrorCode.TopicException)
            {
                logger.LogError("DLQ cannot accept lifecycle record, Kafka error {Code}; source offset retained",
                    exception.Error.Code);
                throw new InvalidOperationException("DLQ configuration must be repaired.");
            }
            catch (KafkaException exception) when (!exception.Error.IsFatal)
            {
                logger.LogWarning("DLQ write failed, Kafka error {Code}", exception.Error.Code);
            }

            await Task.Delay(delay, cancellationToken);
            delay = _settings.NextDelay(delay);
        }
    }

    private static byte[] EncodeNumber(long value) => Encoding.UTF8.GetBytes(value.ToString(CultureInfo.InvariantCulture));
}
