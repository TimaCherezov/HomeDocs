namespace Documents.Application.Abstractions;

public interface IPendingStorageDeletionRepository
{
    void Add(string storageKey);
}
