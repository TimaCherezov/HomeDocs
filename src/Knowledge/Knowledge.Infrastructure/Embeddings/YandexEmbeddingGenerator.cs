using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Knowledge.Application.Abstractions;
using Knowledge.Domain.Indexing;
using Microsoft.Extensions.Options;

namespace Knowledge.Infrastructure.Embeddings;

internal sealed class YandexEmbeddingGenerator(
    HttpClient client,
    IOptions<YandexEmbeddingOptions> options) : IEmbeddingGenerator
{
    public async Task<IndexingResult<float[]>> GenerateAsync(string text, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var request = new HttpRequestMessage(HttpMethod.Post, settings.Endpoint)
        {
            Content = JsonContent.Create(new
            {
                modelUri = $"emb://{settings.FolderId}/{settings.Model}",
                text
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Api-Key", settings.ApiKey);
        request.Headers.Add("x-folder-id", settings.FolderId);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var isTransient = (int)response.StatusCode >= 500
                    || response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout;

                var retryAfter = response.Headers.RetryAfter;
                return IndexingResult<float[]>.Failure(
                    isTransient ? "embedding_service_unavailable" : "embedding_request_rejected",
                    isTransient, dependencyUnavailable: isTransient,
                    retryAfter: retryAfter?.Delta ?? retryAfter?.Date - DateTimeOffset.UtcNow);
            }

            var result = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(
                cancellationToken: cancellationToken);
            if (result?.Embedding is not { } embedding || embedding.Length != DocumentChunk.EmbeddingDimensions
                || embedding.Any(value => !float.IsFinite(value)) || embedding.All(value => value == 0))
            {
                return IndexingResult<float[]>.Failure("embedding_invalid_vector");
            }

            return IndexingResult<float[]>.Success(embedding);
        }
        catch (JsonException)
        {
            return IndexingResult<float[]>.Failure("embedding_invalid_response");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return IndexingResult<float[]>.Failure("embedding_service_unavailable", isTransient: true, dependencyUnavailable: true);
        }
    }

    private sealed record EmbeddingResponse(
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] float[]? Embedding);
}
