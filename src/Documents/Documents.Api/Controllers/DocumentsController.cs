using Documents.Application.Features.DeleteDocument;
using Documents.Application.Features.DownloadDocument;
using Documents.Application.Features.GetDocuments;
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
            content,
            HttpContext.TraceIdentifier);

        var response = await mediator.Send(command, cancellationToken);
        return Accepted(response);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GetDocumentsResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetDocumentsQuery(), cancellationToken);
        return Ok(response);
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new DownloadDocumentQuery(id), cancellationToken);

        if (response is null)
        {
            return NotFound();
        }

        return File(response.Content, response.ContentType, response.FileName);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var deleted = await mediator.Send(
            new DeleteDocumentCommand(id, HttpContext.TraceIdentifier),
            cancellationToken);

        return deleted ? NoContent() : NotFound();
    }
}
