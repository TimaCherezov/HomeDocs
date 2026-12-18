using Amazon.S3;
using Amazon.S3.Model;
using Documents.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Documents.Infrastructure.Storage;

internal sealed class S3DocumentStorage(
    IAmazonS3 s3Client,
    IOptions<ObjectStorageOptions> options)
    : IDocumentStorage
{
    private readonly ObjectStorageOptions _options = options.Value;

    public async Task SaveAsync(
        string storageKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken)
    {
        var request = new PutObjectRequest
        {
            BucketName = _options.Bucket,
            Key = storageKey,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false
        };

        await s3Client.PutObjectAsync(request, cancellationToken);
    }

    public async Task<Stream> DownloadAsync(
        string storageKey,
        CancellationToken cancellationToken)
    {
        var response = await s3Client.GetObjectAsync(
            new GetObjectRequest
            {
                BucketName = _options.Bucket,
                Key = storageKey
            },
            cancellationToken);

        return response.ResponseStream;
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        return s3Client.DeleteObjectAsync(
            new DeleteObjectRequest
            {
                BucketName = _options.Bucket,
                Key = storageKey
            },
            cancellationToken);
    }
}
