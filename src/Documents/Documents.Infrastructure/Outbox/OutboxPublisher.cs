using Confluent.Kafka;
using Documents.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Documents.Infrastructure.Outbox;

internal sealed class OutboxPublisher(
    IUnitOfWork unitOfWork,
    IOptions<KafkaOptions> options,
    ILogger<OutboxPublisher> logger)
{
    private const int BatchSize = 50;

    public async Task PublishPendingAsync(
        IProducer<string, string> producer,
        CancellationToken cancellationToken)
    {
        var messages = await unitOfWork.Outbox.GetMessagesReadyForPublishingAsync(
            DateTimeOffset.UtcNow,
            BatchSize,
            cancellationToken);

        foreach (var message in messages)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var deliveryResult = await producer.ProduceAsync(
                    options.Value.DocumentsLifecycleTopic,
                    new Message<string, string>
                    {
                        Key = message.PartitionKey,
                        Value = message.EnvelopeJson
                    },
                    cancellationToken);

                if (deliveryResult.Status != PersistenceStatus.Persisted)
                {
                    throw new InvalidOperationException(
                        $"Kafka did not confirm message persistence (status: {deliveryResult.Status}).");
                }

                message.MarkProcessed(DateTimeOffset.UtcNow);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                message.MarkFailed(DateTimeOffset.UtcNow, exception.Message);
                logger.LogError(
                    exception,
                    "Failed to publish outbox message {EventId} ({EventType})",
                    message.EventId,
                    message.EventType);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
