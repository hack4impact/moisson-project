using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MoissonMontreal.Api.Receipts;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// Moves a receipt from one status to the next. Answers 404 when the receipt does not exist, 409 when the action is not allowed
/// from its status, 400 for a wrong reason and 403 when an employee approves their own receipt.
/// </summary>
/// <param name="statuses">Service that applies the actions.</param>
[ApiController]
[Route("api/receipts/{receiptId:guid}")]
public class ReceiptStatusController(ReceiptStatusService statuses) : ControllerBase
{
    /// <summary>
    /// Sends a draft for approval.
    /// </summary>
    [HttpPost("submit")]
    [Authorize(Policy = Permissions.ManageReceipts)]
    public Task<ActionResult<ReceiptStatusChangeDto>> Submit(Guid receiptId, CancellationToken cancellationToken) =>
        ApplyAsync(receiptId, ReceiptAction.Submit, null, cancellationToken);

    /// <summary>
    /// Gives the first approval, by the supply director.
    /// </summary>
    [HttpPost("approve-level-1")]
    [Authorize(Policy = Permissions.ApproveReceiptsLevel1)]
    public Task<ActionResult<ReceiptStatusChangeDto>> ApproveLevel1(Guid receiptId, CancellationToken cancellationToken) =>
        ApplyAsync(receiptId, ReceiptAction.ApproveLevel1, null, cancellationToken);

    /// <summary>
    /// Refuses at the first approval, with a reason. The receipt returns to draft.
    /// </summary>
    [HttpPost("refuse-level-1")]
    [Authorize(Policy = Permissions.ApproveReceiptsLevel1)]
    public Task<ActionResult<ReceiptStatusChangeDto>> RefuseLevel1(
        Guid receiptId, ReceiptReasonRequest request, CancellationToken cancellationToken) =>
        ApplyAsync(receiptId, ReceiptAction.RefuseLevel1, request.Reason, cancellationToken);

    /// <summary>
    /// Gives the second approval, by Finance.
    /// </summary>
    [HttpPost("approve-level-2")]
    [Authorize(Policy = Permissions.ApproveReceiptsLevel2)]
    public Task<ActionResult<ReceiptStatusChangeDto>> ApproveLevel2(Guid receiptId, CancellationToken cancellationToken) =>
        ApplyAsync(receiptId, ReceiptAction.ApproveLevel2, null, cancellationToken);

    /// <summary>
    /// Refuses at the second approval, with a reason. The receipt returns to draft.
    /// </summary>
    [HttpPost("refuse-level-2")]
    [Authorize(Policy = Permissions.ApproveReceiptsLevel2)]
    public Task<ActionResult<ReceiptStatusChangeDto>> RefuseLevel2(
        Guid receiptId, ReceiptReasonRequest request, CancellationToken cancellationToken) =>
        ApplyAsync(receiptId, ReceiptAction.RefuseLevel2, request.Reason, cancellationToken);

    /// <summary>
    /// Gives the third and last approval, by the executive director.
    /// </summary>
    [HttpPost("approve-level-3")]
    [Authorize(Policy = Permissions.ApproveReceiptsLevel3)]
    public Task<ActionResult<ReceiptStatusChangeDto>> ApproveLevel3(Guid receiptId, CancellationToken cancellationToken) =>
        ApplyAsync(receiptId, ReceiptAction.ApproveLevel3, null, cancellationToken);

    /// <summary>
    /// Refuses at the third approval, with a reason. The receipt returns to draft.
    /// </summary>
    [HttpPost("refuse-level-3")]
    [Authorize(Policy = Permissions.ApproveReceiptsLevel3)]
    public Task<ActionResult<ReceiptStatusChangeDto>> RefuseLevel3(
        Guid receiptId, ReceiptReasonRequest request, CancellationToken cancellationToken) =>
        ApplyAsync(receiptId, ReceiptAction.RefuseLevel3, request.Reason, cancellationToken);

    /// <summary>
    /// Issues an approved receipt with its number. Answers 422 when a value required on a tax receipt is missing.
    /// </summary>
    [HttpPost("issue")]
    [Authorize(Policy = Permissions.ManageReceipts)]
    public Task<ActionResult<ReceiptStatusChangeDto>> Issue(Guid receiptId, CancellationToken cancellationToken) =>
        ApplyAsync(receiptId, ReceiptAction.Issue, null, cancellationToken);

    /// <summary>
    /// Cancels a receipt, with a reason.
    /// </summary>
    [HttpPost("cancel")]
    [Authorize(Policy = Permissions.ManageReceipts)]
    public Task<ActionResult<ReceiptStatusChangeDto>> Cancel(
        Guid receiptId, ReceiptReasonRequest request, CancellationToken cancellationToken) =>
        ApplyAsync(receiptId, ReceiptAction.Cancel, request.Reason, cancellationToken);

    private async Task<ActionResult<ReceiptStatusChangeDto>> ApplyAsync(
        Guid receiptId, ReceiptAction action, string? reason, CancellationToken cancellationToken)
    {
        try
        {
            return ToDto(await statuses.ApplyAsync(receiptId, action, reason, User, cancellationToken));
        }
        catch (ReceiptNotFoundException e)
        {
            return NotFound(CreateProblem(StatusCodes.Status404NotFound, "Receipt not found", e.Message));
        }
        catch (InvalidReceiptTransitionException e)
        {
            var problem = CreateProblem(StatusCodes.Status409Conflict, "Status change not allowed", e.Message);
            problem.Extensions["currentStatus"] = e.Status;
            problem.Extensions["action"] = e.Action;
            problem.Extensions["allowedActions"] = e.AllowedActions;
            return Conflict(problem);
        }
        catch (InvalidReceiptReasonException e)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(ReceiptReasonRequest.Reason)] = [e.Message],
            }));
        }
        catch (SubmitterCannotApproveException e)
        {
            return StatusCode(StatusCodes.Status403Forbidden, CreateProblem(StatusCodes.Status403Forbidden, "Cannot approve your own receipt", e.Message));
        }
        catch (ReceiptDataMissingException e)
        {
            return UnprocessableEntity(ReceiptProblems.DataMissing(ProblemDetailsFactory, HttpContext, e));
        }
    }

    private ProblemDetails CreateProblem(int status, string title, string detail) =>
        ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, title: title, detail: detail);

    private static ReceiptStatusChangeDto ToDto(AppliedReceiptAction applied) => new(
        applied.Change.ReceiptId,
        applied.ReceiptNumber,
        applied.Change.FromStatus,
        applied.Change.ToStatus,
        applied.Change.ChangedBy.DisplayName,
        applied.Change.ChangedAt,
        applied.Change.Reason,
        applied.AllowedActions);
}
