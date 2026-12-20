using Mediator;

namespace Documents.Application.Features.GetDocuments;

public sealed record GetDocumentsQuery : IQuery<IReadOnlyList<GetDocumentsResponse>>;
