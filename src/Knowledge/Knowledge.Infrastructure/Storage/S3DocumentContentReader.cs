using Amazon.S3;
using Amazon.S3.Model;
using Knowledge.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Knowledge.Infrastructure.Storage;

internal sealed class S3DocumentContentReader(
    IAmazonS3 client,
    IOptions<ObjectStorageOptions> options) : IDocumentContentReader
{
    private const int MaxDocumentSize = 20 * 1024 * 1024;

    public async Task<byte[]> ReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        using var response = await client.GetObjectAsync(new GetObjectRequest
        {
            BucketName = options.Value.Bucket,
            Key = storageKey
        }, cancellationToken);

        if (response.ContentLength > MaxDocumentSize)
        {
            throw new InvalidDataException("Document exceeds the download size limit.");
        }

        using var content = new MemoryStream();
        var buffer = new byte[64 * 1024];
        var stream = response.ResponseStream;
        while (true)
        {
            var bytesRead = await stream.ReadAsync(buffer, cancellationToken);
            if (bytesRead == 0)
            {
                break;
            }

            if (content.Length + bytesRead > MaxDocumentSize)
            {
                throw new InvalidDataException("Document exceeds the download size limit.");
            }

            content.Write(buffer, 0, bytesRead);
        }

        if (response.ContentLength > 0 && content.Length != response.ContentLength)
        {
            throw new IOException("The S3 response length differs from the reported content length.");
        }

        return content.ToArray();
    }
}
