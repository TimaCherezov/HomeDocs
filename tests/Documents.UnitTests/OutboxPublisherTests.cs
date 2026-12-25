using Confluent.Kafka;
using Documents.Domain.Abstractions;
using Documents.Domain.Abstractions.Repositories;
using Documents.Domain.Outbox;
using Documents.Infrastructure.Outbox;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Documents.UnitTests;

public sealed class OutboxPublisherTests
{
    [Fact]
    public async Task PublishPendingAsync_UsesPartitionKeyFromOutboxMessage()
    {
        var message = new OutboxMessage(
            Guid.NewGuid(),
            "DocumentUploaded",
            "document-1",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            """{"payload":{"documentId":"another-document"}}""");

        var outboxRepository = Substitute.For<IOutboxRepository>();
        outboxRepository.GetMessagesReadyForPublishingAsync(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<OutboxMessage>>(new[] { message }));

        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.Outbox.Returns(outboxRepository);
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(1));

        var producer = Substitute.For<IProducer<string, string>>();
        Message<string, string>? publishedMessage = null;
        producer.ProduceAsync(
                "documents-topic",
                Arg.Any<Message<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var messageToPublish = call.ArgAt<Message<string, string>>(1);
                publishedMessage = messageToPublish;

                return Task.FromResult(new DeliveryResult<string, string>
                {
                    Message = messageToPublish,
                    Status = PersistenceStatus.Persisted
                });
            });

        var options = Options.Create(new KafkaOptions
        {
            BootstrapServers = "localhost:9092",
            DocumentsLifecycleTopic = "documents-topic"
        });
        var publisher = new OutboxPublisher(
            unitOfWork,
            options,
            NullLogger<OutboxPublisher>.Instance);

        await publisher.PublishPendingAsync(producer, CancellationToken.None);

        var result = Assert.IsType<Message<string, string>>(publishedMessage);
        Assert.Equal(message.PartitionKey, result.Key);
        Assert.Equal(message.EnvelopeJson, result.Value);
        Assert.NotNull(message.ProcessedAt);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
