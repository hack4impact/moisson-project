using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoissonMontreal.Api.Receipts;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// The tax receipt as a document: its PDF, and the cancellation and replacement of an issued receipt.
/// </summary>
[ApiController]
[Route("api/receipts/{receiptId:guid}")]
public class ReceiptDocumentsController(ReceiptDocumentService documents, ReceiptStatusService statuses) : ControllerBase
{
    /// <summary>
    /// Returns the PDF of the receipt. An issued receipt is printed from what was frozen when it was issued, a cancelled one
    /// with a cancelled banner, and a receipt not issued yet as a preview without a number.
    /// </summary>
    [HttpGet("pdf")]
    [Authorize(Policy = Permissions.ManageReceipts)]
    [Produces("application/pdf")]
    public async Task<IActionResult> Pdf(Guid receiptId, CancellationToken cancellationToken)
    {
        try
        {
            var (number, pdf) = await documents.RenderAsync(receiptId, cancellationToken);
            return File(pdf, "application/pdf", number is null ? $"apercu-{receiptId}.pdf" : $"{number}.pdf");
        }
        catch (ReceiptNotFoundException e)
        {
            return NotFound(CreateProblem(StatusCodes.Status404NotFound, "Receipt not found", e.Message));
        }
        catch (ReceiptNeverIssuedException e)
        {
            return Conflict(CreateProblem(StatusCodes.Status409Conflict, "Receipt never issued", e.Message));
        }
        catch (ReceiptDataMissingException e)
        {
            return UnprocessableEntity(ReceiptProblems.DataMissing(ProblemDetailsFactory, HttpContext, e));
        }
    }

    /// <summary>
    /// Cancels an issued receipt and creates its replacement in Draft, which refers to the cancelled receipt.
    /// </summary>
    [HttpPost("replace")]
    [Authorize(Policy = Permissions.ManageReceipts)]
    public async Task<ActionResult<ReceiptReplacementDto>> Replace(
        Guid receiptId, ReceiptReasonRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var (cancellation, replacement) = await statuses.ReplaceAsync(receiptId, request.Reason, User, cancellationToken);
            return Created(
                $"/api/receipts/{replacement.Id}/pdf",
                new ReceiptReplacementDto(receiptId, cancellation.ReceiptNumber, replacement.Id));
        }
        catch (ReceiptNotFoundException e)
        {
            return NotFound(CreateProblem(StatusCodes.Status404NotFound, "Receipt not found", e.Message));
        }
        catch (ReceiptNotReplaceableException e)
        {
            var problem = CreateProblem(StatusCodes.Status409Conflict, "Receipt cannot be replaced", e.Message);
            problem.Extensions["currentStatus"] = e.Status;
            return Conflict(problem);
        }
        catch (InvalidReceiptReasonException e)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(ReceiptReasonRequest.Reason)] = [e.Message],
            }));
        }
    }

    private ProblemDetails CreateProblem(int status, string title, string detail) =>
        ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, title: title, detail: detail);
}
