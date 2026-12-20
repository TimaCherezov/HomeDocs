using Documents.Application.Abstractions;
using Mediator;

namespace Documents.Application.Features.GetDocuments;

public sealed class GetDocumentsHandler(IUnitOfWork unitOfWork)
    : IQueryHandler<GetDocumentsQuery, IReadOnlyList<GetDocumentsResponse>>
{
    public async ValueTask<IReadOnlyList<GetDocumentsResponse>> Handle(
        GetDocumentsQuery query,
        CancellationToken cancellationToken)
    {
        var documents = await unitOfWork.Documents.ListAsync(cancellationToken);

        return documents
            .Select(GetDocumentsMapper.ToResponse)
            .ToArray();
    }
}
