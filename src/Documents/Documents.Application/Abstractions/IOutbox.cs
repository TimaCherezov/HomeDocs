using Documents.Application.Outbox;

namespace Documents.Application.Abstractions;

public interface IOutbox
{
    void Add<T>(EventEnvelope<T> envelope);
}
