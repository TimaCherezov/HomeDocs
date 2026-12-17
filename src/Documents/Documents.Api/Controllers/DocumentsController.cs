using Documents.Application.Features.UploadDocument;
using Documents.Api.Contracts;
using Documents.Domain.Documents;
using Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Documents.Api.Controllers;

[ApiController]
[Route("api/v1/documents")]
public sealed class DocumentsController(IMediator mediator) : ControllerBase
{
    private const long MultipartOverheadAllowanceBytes = 1024 * 1024;

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DocumentFileRules.MaxSizeBytes + MultipartOverheadAllowanceBytes)]
    public async Task<ActionResult<UploadDocumentResponse>> Upload(
        [FromForm] UploadDocumentRequest request,
        CancellationToken cancellationToken)
    {
        await using var content = request.File.OpenReadStream();

        var command = new UploadDocumentCommand(
            request.File.FileName,
            request.File.ContentType,
            request.File.Length,
            content);

        var response = await mediator.Send(command, cancellationToken);
        return Accepted(response);
    }
}
