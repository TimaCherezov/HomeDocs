using Mediator;

namespace Documents.Application.Features.DeleteDocument;

public sealed record DeleteDocumentCommand(
    Guid Id,
    string CorrelationId) : ICommand<bool>;
