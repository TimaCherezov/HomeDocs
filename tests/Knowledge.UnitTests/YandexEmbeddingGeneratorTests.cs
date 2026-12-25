using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Knowledge.Domain.Indexing;
using Knowledge.Infrastructure.Embeddings;
using Microsoft.Extensions.Options;

namespace Knowledge.UnitTests;

public sealed class YandexEmbeddingGeneratorTests
{
    [Fact]
    public async Task GenerateAsync_UsesDocumentModelAndAcceptsQuotedVectorComponents()
    {
        using var client = new HttpClient(new StubHandler(async (request, cancellationToken) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("Api-Key", request.Headers.Authorization?.Scheme);
            Assert.Equal("test-key", request.Headers.Authorization?.Parameter);
            Assert.Equal("example-folder", Assert.Single(request.Headers.GetValues("x-folder-id")));

            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
            Assert.Equal("emb://example-folder/text-search-doc/latest", body.GetProperty("modelUri").GetString());
            Assert.Equal("Example text", body.GetProperty("text").GetString());

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { embedding = Enumerable.Repeat("0.5", DocumentChunk.EmbeddingDimensions) })
            };
        }));

        var result = await CreateGenerator(client).GenerateAsync("Example text", default);

        Assert.Null(result.Error);
        Assert.NotNull(result.Value);
        Assert.Equal(DocumentChunk.EmbeddingDimensions, result.Value.Length);
        Assert.All(result.Value, value => Assert.Equal(0.5f, value));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    public async Task GenerateAsync_ClassifiesHttpErrors(HttpStatusCode status, bool transient)
    {
        using var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(status))));

        var result = await CreateGenerator(client).GenerateAsync("Example text", default);

        Assert.Null(result.Value);
        Assert.NotNull(result.Error);
        Assert.Equal(transient, result.Error.IsTransient);
    }

    [Fact]
    public async Task GenerateAsync_RejectsVectorWithWrongDimensions()
    {
        using var client = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { embedding = new[] { 0.5f } })
            })));

        var result = await CreateGenerator(client).GenerateAsync("Example text", default);

        Assert.Equal("embedding_invalid_vector", result.Error?.Code);
    }

    private static YandexEmbeddingGenerator CreateGenerator(HttpClient client) =>
        new(client, Options.Create(new YandexEmbeddingOptions { FolderId = "example-folder", ApiKey = "test-key" }));

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
