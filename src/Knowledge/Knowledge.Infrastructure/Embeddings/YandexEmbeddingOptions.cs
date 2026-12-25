namespace Knowledge.Infrastructure.Embeddings;

public sealed class YandexEmbeddingOptions
{
    public const string Section = "YandexEmbeddings";

    public string ApiKey { get; init; } = string.Empty;
    public string FolderId { get; init; } = string.Empty;
    public string Model { get; init; } = "text-search-doc/latest";
    public string Endpoint { get; init; } = "https://ai.api.cloud.yandex.net/foundationModels/v1/textEmbedding";
    public int TimeoutSeconds { get; init; } = 15;
}
