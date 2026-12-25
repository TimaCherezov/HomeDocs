using Knowledge.Domain.Indexing;

namespace Knowledge.Application.Abstractions;

public sealed record LocatedText(string Text, DocumentLocation Location);
