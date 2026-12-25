using Knowledge.Application.Abstractions;
using Knowledge.Domain.Indexing;
using Mediator;

namespace Knowledge.Application.Features.DeleteDocumentIndex;

public sealed record DeleteDocumentIndexCommand(ProcessedEvent Source) : ICommand<IndexingError?>;
