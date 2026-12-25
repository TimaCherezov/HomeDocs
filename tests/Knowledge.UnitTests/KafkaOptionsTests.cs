using Knowledge.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;

namespace Knowledge.UnitTests;

public sealed class KafkaOptionsTests
{
    [Fact]
    public void Bind_UsesStreamSettingsAndKeepsInternalRetryDefaults()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Kafka:GroupId"] = "test-indexer",
                ["Kafka:SourceEpoch"] = "2",
                ["Kafka:MaxAttempts"] = "1",
                ["Kafka:InitialRetryDelayMs"] = "10",
                ["Kafka:MaxRetryDelayMs"] = "20"
            }).Build();

        var options = config.GetRequiredSection(KafkaOptions.Section).Get<KafkaOptions>();

        Assert.NotNull(options);
        Assert.Equal("test-indexer", options.GroupId);
        Assert.Equal(2, options.SourceEpoch);
        Assert.Equal(3, options.MaxAttempts);
        Assert.Equal(500, options.InitialRetryDelayMs);
        Assert.Equal(30_000, options.MaxRetryDelayMs);
    }
}
