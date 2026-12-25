using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Knowledge.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Knowledge.Infrastructure.Storage;

internal sealed class S3DocumentContentReader(
    IAmazonS3 client,
    IOptions<ObjectStorageOptions> options) : IDocumentContentReader
{
    internal const int MaxDocumentSize = 20 * 1024 * 1024;

    public async Task<IndexingResult<byte[]>> ReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = options.Value.Bucket,
                Key = storageKey
            }, cancellationToken);

            if (response.ContentLength > MaxDocumentSize)
            {
                return IndexingResult<byte[]>.Failure("document_too_large");
            }

            using var content = new MemoryStream();
            var buffer = new byte[64 * 1024];
            var stream = response.ResponseStream;
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (content.Length + read > MaxDocumentSize)
                {
                    return IndexingResult<byte[]>.Failure("document_too_large");
                }

                content.Write(buffer, 0, read);
            }

            if (response.ContentLength > 0 && content.Length != response.ContentLength)
            {
                return IndexingResult<byte[]>.Failure("storage_incomplete_read", isTransient: true);
            }

            return IndexingResult<byte[]>.Success(content.ToArray());
        }
        catch (AmazonServiceException exception) when (
            exception.ErrorCode is "NoSuchKey" or "NotFound" || exception.StatusCode == HttpStatusCode.NotFound)
        {
            return IndexingResult<byte[]>.Failure("storage_not_found");
        }
        catch (AmazonServiceException exception) when (
            exception.ErrorCode == "AccessDenied" || exception.StatusCode == HttpStatusCode.Forbidden)
        {
            return IndexingResult<byte[]>.Failure("storage_access_denied");
        }
        catch (AmazonServiceException exception)
        {
            var isTransient = (int)exception.StatusCode >= 500
                || exception.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests
                || exception.ErrorCode is "RequestTimeout" or "RequestTimeoutException" or "SlowDown" or "Throttling"
                || (int)exception.StatusCode == 0
                    && exception.InnerException is HttpRequestException or IOException or TimeoutException;
            return IndexingResult<byte[]>.Failure(
                isTransient ? "storage_unavailable" : "storage_request_rejected",
                isTransient, dependencyUnavailable: isTransient);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or TimeoutException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return IndexingResult<byte[]>.Failure("storage_unavailable", isTransient: true, dependencyUnavailable: true);
        }
    }
}
