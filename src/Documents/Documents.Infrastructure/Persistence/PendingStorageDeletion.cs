namespace Documents.Infrastructure.Persistence;

public sealed record PendingStorageDeletion(string StorageKey, DateTimeOffset NextAttemptAt);
