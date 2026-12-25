using Amazon.Runtime;
using Amazon.S3;
using Documents.Application.Abstractions;
using Documents.Infrastructure.Outbox;
using Documents.Infrastructure.Persistence;
using Documents.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Documents.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDocumentsInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "Connection string 'DocumentsDb' is not configured.",
                nameof(connectionString));
        }

        services.AddDbContext<DocumentsDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<OutboxPublisher>();
        services.AddHostedService<OutboxPublisherWorker>();
        services.AddHostedService<StorageDeletionWorker>();

        services.AddOptions<KafkaOptions>()
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.BootstrapServers),
                $"{KafkaOptions.Section}:BootstrapServers is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.DocumentsLifecycleTopic),
                $"{KafkaOptions.Section}:DocumentsLifecycleTopic is required.")
            .ValidateOnStart();

        services.AddOptions<ObjectStorageOptions>()
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ServiceUrl)
                    && Uri.TryCreate(options.ServiceUrl, UriKind.Absolute, out var serviceUri)
                    && (serviceUri.Scheme == Uri.UriSchemeHttp
                        || serviceUri.Scheme == Uri.UriSchemeHttps),
                $"{ObjectStorageOptions.Section}:ServiceUrl must be an absolute HTTP or HTTPS URL.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.AccessKey),
                $"{ObjectStorageOptions.Section}:AccessKey is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.SecretKey),
                $"{ObjectStorageOptions.Section}:SecretKey is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Bucket),
                $"{ObjectStorageOptions.Section}:Bucket is required.")
            .ValidateOnStart();

        services.AddSingleton<IAmazonS3>(serviceProvider =>
        {
            var objectStorageOptions = serviceProvider
                .GetRequiredService<IOptions<ObjectStorageOptions>>()
                .Value;

            var config = new AmazonS3Config
            {
                ServiceURL = objectStorageOptions.ServiceUrl,
                ForcePathStyle = objectStorageOptions.ForcePathStyle,
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
            };

            return new AmazonS3Client(
                new BasicAWSCredentials(
                    objectStorageOptions.AccessKey,
                    objectStorageOptions.SecretKey),
                config);
        });
        services.AddScoped<IDocumentStorage, S3DocumentStorage>();

        return services;
    }
}
