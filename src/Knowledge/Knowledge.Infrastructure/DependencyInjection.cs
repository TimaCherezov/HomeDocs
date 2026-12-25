using Amazon.Runtime;
using Amazon.S3;
using Knowledge.Application.Abstractions;
using Knowledge.Application.Features.IndexDocument;
using Knowledge.Infrastructure.Embeddings;
using Knowledge.Infrastructure.Messaging;
using Knowledge.Infrastructure.Persistence;
using Knowledge.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pgvector.EntityFrameworkCore;

namespace Knowledge.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddKnowledgeInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("KnowledgeDb");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'KnowledgeDb' is not configured.");
        }

        services.AddDbContext<KnowledgeDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql => npgsql.UseVector()));
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddOptions<KafkaOptions>()
            .Bind(configuration.GetRequiredSection(KafkaOptions.Section))
            .Validate(options => !string.IsNullOrWhiteSpace(options.BootstrapServers)
                && !string.IsNullOrWhiteSpace(options.GroupId)
                && !string.IsNullOrWhiteSpace(options.DocumentsLifecycleTopic)
                && !string.IsNullOrWhiteSpace(options.DeadLetterTopic)
                && options.DocumentsLifecycleTopic != options.DeadLetterTopic,
                "Kafka broker, group and distinct lifecycle/DLQ topics are required.")
            .Validate(options => options.SourceEpoch > 0, "Kafka:SourceEpoch must be positive.")
            .ValidateOnStart();

        services.AddOptions<ChunkingOptions>()
            .Bind(configuration.GetRequiredSection(ChunkingOptions.Section))
            .Validate(options => options.Size is >= 16 and <= 2048
                && options.Overlap >= 0 && options.Overlap < options.Size - 2,
                "Chunking size must be 16–2048 characters with a smaller overlap.")
            .ValidateOnStart();
        services.AddSingleton(serviceProvider =>
            new DocumentChunker(serviceProvider.GetRequiredService<IOptions<ChunkingOptions>>().Value));

        services.AddOptions<ObjectStorageOptions>()
            .Bind(configuration.GetRequiredSection(ObjectStorageOptions.Section))
            .Validate(options => Uri.TryCreate(options.ServiceUrl, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && !string.IsNullOrWhiteSpace(options.AccessKey)
                && !string.IsNullOrWhiteSpace(options.SecretKey)
                && !string.IsNullOrWhiteSpace(options.Bucket),
                "ObjectStorage URL, bucket and read-only credentials are required.")
            .ValidateOnStart();

        services.AddSingleton<IAmazonS3>(serviceProvider =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<ObjectStorageOptions>>().Value;
            return new AmazonS3Client(new BasicAWSCredentials(options.AccessKey, options.SecretKey), new AmazonS3Config
            {
                ServiceURL = options.ServiceUrl,
                ForcePathStyle = options.ForcePathStyle,
                MaxErrorRetry = 0,
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
            });
        });
        services.AddScoped<IDocumentContentReader, S3DocumentContentReader>();

        services.AddOptions<YandexEmbeddingOptions>()
            .Bind(configuration.GetRequiredSection(YandexEmbeddingOptions.Section))
            .Validate(options => Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps
                && !string.IsNullOrWhiteSpace(options.ApiKey)
                && !string.IsNullOrWhiteSpace(options.FolderId)
                && !string.IsNullOrWhiteSpace(options.Model)
                && options.TimeoutSeconds is >= 1 and <= 120,
                "YandexEmbeddings HTTPS endpoint, API key, folder, model and timeout are required.")
            .ValidateOnStart();
        services.AddHttpClient<IEmbeddingGenerator, YandexEmbeddingGenerator>((serviceProvider, client) =>
            {
                var options = serviceProvider.GetRequiredService<IOptions<YandexEmbeddingOptions>>().Value;
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();

        services.AddHostedService<KafkaConsumerWorker>();
        return services;
    }
}
