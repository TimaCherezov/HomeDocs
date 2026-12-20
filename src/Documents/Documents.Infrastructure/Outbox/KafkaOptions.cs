namespace Documents.Infrastructure.Outbox;

public sealed class KafkaOptions
{
    public const string Section = "Kafka";

    public string BootstrapServers { get; init; } = string.Empty;

    public string DocumentsLifecycleTopic { get; init; } = string.Empty;
}
