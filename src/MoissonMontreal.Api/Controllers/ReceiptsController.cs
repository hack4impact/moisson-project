using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoissonMontreal.Api.Receipts;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// Lists the receipts, prepares them and corrects them while they are drafts.
/// Every role takes part in the life of a receipt, so any employee with an active account can read them. Preparing and correcting
/// one requires <see cref="Permissions.ManageReceipts"/>, and exporting them <see cref="Permissions.ExportData"/>.
/// </summary>
/// <param name="queries">Reads the receipts.</param>
/// <param name="drafts">Prepares and corrects the drafts.</param>
[ApiController]
[Route("api/receipts")]
public class ReceiptsController(ReceiptQueries queries, ReceiptDraftService drafts) : ControllerBase
{
    /// <summary>
    /// Largest page the API returns.
    /// </summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Lists receipts, most recent first.
    /// </summary>
    /// <param name="q">Words of the donor name, receipt number or Business Central document.</param>
    /// <param name="donorId">Only the receipts of this donor.</param>
    /// <param name="from">First day, in Montreal time.</param>
    /// <param name="to">Last day, in Montreal time.</param>
    /// <param name="status">Only these statuses. Can be repeated.</param>
    /// <param name="toApprove">True for the receipts the signed-in employee can approve now.</param>
    /// <param name="page">Number of the page, starting at 1.</param>
    /// <param name="pageSize">Receipts per page.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ReceiptSummaryDto>>> List(
        [FromQuery] string? q,
        [FromQuery] Guid? donorId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] ReceiptStatus[]? status,
        [FromQuery] bool toApprove = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > MaxPageSize)
        {
            return BadRequest(ProblemDetailsFactory.CreateProblemDetails(
                HttpContext,
                StatusCodes.Status400BadRequest,
                title: "Invalid page",
                detail: $"page must be 1 or more, and pageSize between 1 and {MaxPageSize}."));
        }

        return await queries.ListAsync(new ReceiptFilter(q, donorId, from, to, status, toApprove), page, pageSize, User, cancellationToken);
    }

    /// <summary>
    /// Exports the receipts found as a CSV file, one row per food item.
    /// </summary>
    /// <param name="q">Words of the donor name, receipt number or Business Central document.</param>
    /// <param name="donorId">Only the receipts of this donor.</param>
    /// <param name="from">First day, in Montreal time.</param>
    /// <param name="to">Last day, in Montreal time.</param>
    /// <param name="status">Only these statuses. Can be repeated.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpGet("export")]
    [Authorize(Policy = Permissions.ExportData)]
    [Produces("text/csv")]
    public async Task<IActionResult> Export(
        [FromQuery] string? q,
        [FromQuery] Guid? donorId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] ReceiptStatus[]? status,
        CancellationToken cancellationToken)
    {
        var rows = await queries.ExportAsync(new ReceiptFilter(q, donorId, from, to, status), User, cancellationToken);
        return File(ReceiptCsv.Write(rows), "text/csv", $"recus-{ReceiptDocumentService.ToMontrealDate(DateTimeOffset.UtcNow):yyyy-MM-dd}.csv");
    }

    /// <summary>
    /// Returns a receipt with its food items, its history and the actions the signed-in employee can do.
    /// </summary>
    /// <param name="receiptId">Identifier of the receipt.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpGet("{receiptId:guid}")]
    public async Task<ActionResult<ReceiptDetailDto>> Get(Guid receiptId, CancellationToken cancellationToken) =>
        await queries.FindAsync(receiptId, User, cancellationToken) is { } receipt ? receipt : ReceiptNotFound(receiptId);

    /// <summary>
    /// Prepares a receipt from an import, or adds the new food items of its document to the draft it already has.
    /// </summary>
    /// <param name="request">The import.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpPost("from-import")]
    [Authorize(Policy = Permissions.ManageReceipts)]
    public async Task<ActionResult<ReceiptPreparedDto>> PrepareFromImport(ReceiptFromImportRequest request, CancellationToken cancellationToken)
    {
        if (request.DonationImportId is not { } importId)
        {
            return Invalid(nameof(request.DonationImportId), "DonationImportId is required.");
        }

        try
        {
            return await drafts.PrepareFromImportAsync(importId, User, cancellationToken) is { } receiptId
                ? CreatedAtAction(nameof(Get), new { receiptId }, new ReceiptPreparedDto(receiptId))
                : NotFound(Problem(StatusCodes.Status404NotFound, "Import not found", $"Import {importId} does not exist."));
        }
        catch (NothingToReceiptException e)
        {
            return Conflict(Problem(StatusCodes.Status409Conflict, "Nothing to put on a receipt", e.Message));
        }
        catch (DbUpdateException e) when (ReceiptDraftService.IsFoodItemTaken(e))
        {
            return Conflict(Problem(StatusCodes.Status409Conflict, "Food item already on a receipt", "A food item was put on another receipt in the meantime. Try again."));
        }
    }

    /// <summary>
    /// Saves a donation typed by hand and prepares its receipt.
    /// </summary>
    /// <param name="request">The donation.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpPost("manual")]
    [Authorize(Policy = Permissions.ManageReceipts)]
    public async Task<ActionResult<ReceiptPreparedDto>> CreateManual(ManualDonationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var receiptId = await drafts.CreateManualAsync(request, User, cancellationToken);
            return CreatedAtAction(nameof(Get), new { receiptId }, new ReceiptPreparedDto(receiptId));
        }
        catch (InvalidDonationException e)
        {
            return ValidationProblem(new ValidationProblemDetails(e.Errors));
        }
    }

    /// <summary>
    /// Corrects the quantity and the quality of a food item of a draft.
    /// </summary>
    /// <param name="receiptId">Identifier of the receipt.</param>
    /// <param name="foodItemId">Identifier of the food item.</param>
    /// <param name="request">Corrected values.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpPut("{receiptId:guid}/lines/{foodItemId:guid}")]
    [Authorize(Policy = Permissions.ManageReceipts)]
    public Task<ActionResult<ReceiptDetailDto>> UpdateLine(
        Guid receiptId, Guid foodItemId, ReceiptLineRequest request, CancellationToken cancellationToken) =>
        EditAsync(receiptId, () => drafts.UpdateLineAsync(receiptId, foodItemId, request, User, cancellationToken), cancellationToken);

    /// <summary>
    /// Takes a food item off a draft.
    /// </summary>
    /// <param name="receiptId">Identifier of the receipt.</param>
    /// <param name="foodItemId">Identifier of the food item.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpDelete("{receiptId:guid}/lines/{foodItemId:guid}")]
    [Authorize(Policy = Permissions.ManageReceipts)]
    public Task<ActionResult<ReceiptDetailDto>> RemoveLine(Guid receiptId, Guid foodItemId, CancellationToken cancellationToken) =>
        EditAsync(receiptId, () => drafts.RemoveLineAsync(receiptId, foodItemId, User, cancellationToken), cancellationToken);

    /// <summary>
    /// Applies a correction, then returns the receipt as it is now.
    /// </summary>
    private async Task<ActionResult<ReceiptDetailDto>> EditAsync(Guid receiptId, Func<Task<bool>> edit, CancellationToken cancellationToken)
    {
        try
        {
            if (!await edit())
            {
                return NotFound(Problem(StatusCodes.Status404NotFound, "Food item not found", "This food item is not on the receipt."));
            }

            return (await queries.FindAsync(receiptId, User, cancellationToken))!;
        }
        catch (ReceiptNotFoundException)
        {
            return ReceiptNotFound(receiptId);
        }
        catch (ReceiptNotEditableException e)
        {
            var problem = Problem(StatusCodes.Status409Conflict, "Receipt cannot be changed", e.Message);
            problem.Extensions["currentStatus"] = e.Status;
            return Conflict(problem);
        }
        catch (InvalidDonationException e)
        {
            return ValidationProblem(new ValidationProblemDetails(e.Errors));
        }
    }

    /// <summary>
    /// Builds a 404 answer for a receipt.
    /// </summary>
    private NotFoundObjectResult ReceiptNotFound(Guid receiptId) =>
        NotFound(Problem(StatusCodes.Status404NotFound, "Receipt not found", new ReceiptNotFoundException(receiptId).Message));

    /// <summary>
    /// Builds a 400 answer about one field.
    /// </summary>
    private ActionResult Invalid(string field, string message) =>
        ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { [field] = [message] }));

    /// <summary>
    /// Builds the body of an error.
    /// </summary>
    private ProblemDetails Problem(int status, string title, string detail) =>
        ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, title: title, detail: detail);
}
