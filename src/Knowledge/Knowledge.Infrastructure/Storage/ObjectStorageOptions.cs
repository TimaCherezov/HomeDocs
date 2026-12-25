namespace Knowledge.Infrastructure.Storage;

public sealed class ObjectStorageOptions
{
    public const string Section = "ObjectStorage";

    public string ServiceUrl { get; init; } = string.Empty;
    public string AccessKey { get; init; } = string.Empty;
    public string SecretKey { get; init; } = string.Empty;
    public string Bucket { get; init; } = string.Empty;
    public bool ForcePathStyle { get; init; } = true;
}
