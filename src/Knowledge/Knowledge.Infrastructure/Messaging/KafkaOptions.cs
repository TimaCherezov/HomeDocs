namespace Knowledge.Infrastructure.Messaging;

public sealed class KafkaOptions
{
    public const string Section = "Kafka";

    public string BootstrapServers { get; init; } = "localhost:9092";
    public string GroupId { get; init; } = "homedocs-knowledge-indexer-v1";
    public string DocumentsLifecycleTopic { get; init; } = "homedocs.documents.lifecycle.v1";
    public string DeadLetterTopic { get; init; } = "homedocs.documents.lifecycle.dlq.v1";
    public int SourceEpoch { get; init; } = 1;

    internal int MaxAttempts { get; init; } = 3;
    internal int InitialRetryDelayMs { get; init; } = 500;
    internal int MaxRetryDelayMs { get; init; } = 30_000;

    internal int NextDelay(int previousDelay) => (int)Math.Min(2L * previousDelay, MaxRetryDelayMs);
}
