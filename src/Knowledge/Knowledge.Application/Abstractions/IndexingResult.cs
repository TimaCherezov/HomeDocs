namespace Knowledge.Application.Abstractions;

public sealed record IndexingError(
    string Code,
    bool IsTransient = false,
    bool DependencyUnavailable = false,
    TimeSpan? RetryAfter = null);

public sealed class IndexingResult<T>
    where T : class
{
    private IndexingResult(T? value, IndexingError? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }
    public IndexingError? Error { get; }

    public static IndexingResult<T> Success(T value) => new(value, null);

    public static IndexingResult<T> Failure(
        string code, bool isTransient = false, bool dependencyUnavailable = false, TimeSpan? retryAfter = null) =>
        new(null, new IndexingError(code, isTransient, dependencyUnavailable, retryAfter));
}
