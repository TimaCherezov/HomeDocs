using System.Text;
using Confluent.Kafka;
using Knowledge.Application.Abstractions;
using Knowledge.Domain.Indexing;
using Knowledge.Infrastructure.Messaging;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Knowledge.UnitTests;

public sealed class KafkaConsumerWorkerTests
{
    [Fact]
    public async Task ProcessMessage_RetriesTransientFailureAndReturnsAfterSuccessfulDispatch()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ICommand<IndexingError?>>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<IndexingError?>(new IndexingError("storage_unavailable", IsTransient: true)),
                new ValueTask<IndexingError?>((IndexingError?)null));
        using var services = new ServiceCollection().AddScoped<IMediator>(_ => mediator).BuildServiceProvider();
        using var worker = CreateWorker(services);
        var producer = Substitute.For<IProducer<byte[], byte[]>>();

        await worker.ProcessMessageAsync(producer, CreateMessage(DocumentLifecycleEventTests.Envelope("DocumentUploaded")), default);

        await mediator.Received(2).Send(Arg.Any<ICommand<IndexingError?>>(), Arg.Any<CancellationToken>());
        await producer.DidNotReceiveWithAnyArgs().ProduceAsync(default(string)!, default!, default);
    }

    [Fact]
    public async Task ProcessMessage_RetriesDlqWithoutDispatchingAndPreservesRawRecord()
    {
        var producer = Substitute.For<IProducer<byte[], byte[]>>();
        Message<byte[], byte[]>? deadLetter = null;
        producer.ProduceAsync("homedocs.documents.lifecycle.dlq.v1",
                Arg.Any<Message<byte[], byte[]>>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<DeliveryResult<byte[], byte[]>>(new KafkaException(new Error(ErrorCode.Local_MsgTimedOut))),
                call =>
                {
                    deadLetter = call.Arg<Message<byte[], byte[]>>();
                    return Task.FromResult(new DeliveryResult<byte[], byte[]> { Status = PersistenceStatus.Persisted });
                });
        using var services = new ServiceCollection().BuildServiceProvider();
        using var worker = CreateWorker(services);
        var message = CreateMessage([0xff, 0x00, 0x31]);

        await worker.ProcessMessageAsync(producer, message, default);

        await producer.Received(2).ProduceAsync("homedocs.documents.lifecycle.dlq.v1",
            Arg.Any<Message<byte[], byte[]>>(), Arg.Any<CancellationToken>());
        Assert.NotNull(deadLetter);
        Assert.Equal(message.Message.Key, deadLetter.Key);
        Assert.Equal(message.Message.Value, deadLetter.Value);
        Assert.Equal("homedocs.documents.lifecycle.v1", ReadHeader(deadLetter, "source-topic"));
        Assert.Equal("5", ReadHeader(deadLetter, "source-partition"));
        Assert.Equal("42", ReadHeader(deadLetter, "source-offset"));
        Assert.Equal("1", ReadHeader(deadLetter, "source-epoch"));
        Assert.Equal("invalid_envelope", ReadHeader(deadLetter, "failure-reason"));
        Assert.Equal("0", ReadHeader(deadLetter, "attempt-count"));
    }

    [Fact]
    public async Task ConsumeRecord_SuspendsCommitDuringDependencyOutage()
    {
        var consumer = Substitute.For<IConsumer<byte[], byte[]>>();
        var record = CreateMessage(DocumentLifecycleEventTests.Envelope("DocumentDeleted"));
        consumer.Assignment.Returns([record.TopicPartition]);
        var mediator = Substitute.For<IMediator>();
        var attempts = 0;
        mediator.Send(Arg.Any<ICommand<IndexingError?>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (++attempts == 1)
                {
                    return new ValueTask<IndexingError?>(new IndexingError("knowledge_db_unavailable", true, true));
                }

                consumer.DidNotReceive().Commit(record);
                return new ValueTask<IndexingError?>((IndexingError?)null);
            });
        using var services = new ServiceCollection().AddScoped<IMediator>(_ => mediator).BuildServiceProvider();
        using var worker = CreateWorker(services, maxAttempts: 1);
        using var ownership = new CancellationTokenSource();
        var producer = Substitute.For<IProducer<byte[], byte[]>>();

        await worker.ConsumeRecordAsync(consumer, producer, record, ownership);

        consumer.Received(1).Commit(record);
        await producer.DidNotReceiveWithAnyArgs().ProduceAsync(default(string)!, default!, default);
    }

    [Fact]
    public async Task ConsumeRecord_ConfirmsAmbiguousCommitThroughInboxBeforeDlq()
    {
        var consumer = Substitute.For<IConsumer<byte[], byte[]>>();
        var record = CreateMessage(DocumentLifecycleEventTests.Envelope("DocumentUploaded"));
        consumer.Assignment.Returns([record.TopicPartition]);
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ICommand<IndexingError?>>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<IndexingError?>(new IndexingError("indexing_timeout", true)));
        var unit = Substitute.For<IUnitOfWork>();
        unit.ConfirmIndexAsync(Arg.Any<ProcessedEvent>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        using var services = new ServiceCollection()
            .AddScoped<IMediator>(_ => mediator).AddScoped<IUnitOfWork>(_ => unit).BuildServiceProvider();
        using var worker = CreateWorker(services, maxAttempts: 1);
        using var ownership = new CancellationTokenSource();
        var producer = Substitute.For<IProducer<byte[], byte[]>>();

        await worker.ConsumeRecordAsync(consumer, producer, record, ownership);

        await unit.Received(1).ConfirmIndexAsync(Arg.Any<ProcessedEvent>(), Arg.Any<CancellationToken>());
        consumer.Received(1).Commit(record);
        await producer.DidNotReceiveWithAnyArgs().ProduceAsync(default(string)!, default!, default);
    }

    [Fact]
    public async Task ConsumeRecord_LeavesOffsetUncommittedOnRevocation()
    {
        var consumer = Substitute.For<IConsumer<byte[], byte[]>>();
        var record = CreateMessage(DocumentLifecycleEventTests.Envelope("DocumentUploaded"));
        consumer.Assignment.Returns([record.TopicPartition]);
        using var ownership = new CancellationTokenSource();
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ICommand<IndexingError?>>(), Arg.Any<CancellationToken>())
            .Returns(call => WaitForRevocationAsync(call.Arg<CancellationToken>()));
        consumer.Consume(Arg.Any<TimeSpan>()).Returns(_ =>
        {
            ownership.Cancel();
            return null!;
        });
        using var services = new ServiceCollection().AddScoped<IMediator>(_ => mediator).BuildServiceProvider();
        using var worker = CreateWorker(services);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            worker.ConsumeRecordAsync(consumer, Substitute.For<IProducer<byte[], byte[]>>(), record, ownership));
        consumer.DidNotReceive().Commit(record);
    }

    [Fact]
    public async Task ConsumeRecord_StopsOnPermanentDlqErrorWithoutCommit()
    {
        var consumer = Substitute.For<IConsumer<byte[], byte[]>>();
        var record = CreateMessage([0xff]);
        consumer.Assignment.Returns([record.TopicPartition]);
        var producer = Substitute.For<IProducer<byte[], byte[]>>();
        producer.ProduceAsync("homedocs.documents.lifecycle.dlq.v1",
                Arg.Any<Message<byte[], byte[]>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<DeliveryResult<byte[], byte[]>>(
                new KafkaException(new Error(ErrorCode.TopicAuthorizationFailed))));
        using var services = new ServiceCollection().BuildServiceProvider();
        using var worker = CreateWorker(services);
        using var ownership = new CancellationTokenSource();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            worker.ConsumeRecordAsync(consumer, producer, record, ownership));
        consumer.DidNotReceive().Commit(record);
        await producer.Received(1).ProduceAsync("homedocs.documents.lifecycle.dlq.v1",
            Arg.Any<Message<byte[], byte[]>>(), Arg.Any<CancellationToken>());
    }

    private static async ValueTask<IndexingError?> WaitForRevocationAsync(CancellationToken token)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, token);
        return null;
    }

    private static string ReadHeader(Message<byte[], byte[]> message, string key) =>
        Encoding.UTF8.GetString(message.Headers.GetLastBytes(key));

    private static KafkaConsumerWorker CreateWorker(IServiceProvider services, int maxAttempts = 3) =>
        new(services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new KafkaOptions { InitialRetryDelayMs = 1, MaxRetryDelayMs = 2, MaxAttempts = maxAttempts }),
            NullLogger<KafkaConsumerWorker>.Instance);

    private static ConsumeResult<byte[], byte[]> CreateMessage(byte[] value) => new()
    {
        Topic = "homedocs.documents.lifecycle.v1",
        Partition = new Partition(5),
        Offset = new Offset(42),
        Message = new Message<byte[], byte[]> { Key = DocumentLifecycleEventTests.Key(), Value = value }
    };
}
