using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MoissonMontreal.Api.Authorization;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Pricing;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Changes the status of receipts.
/// </summary>
/// <param name="db">Database context of the request.</param>
/// <param name="users">Service that finds the app account of the employee.</param>
/// <param name="issuer">Details of Moisson Montréal printed on the receipts.</param>
public class ReceiptStatusService(MoissonDbContext db, UserLookupService users, IOptionsSnapshot<ReceiptIssuer> issuer)
{
    /// <summary>
    /// Applies an action to a receipt: checks it against <see cref="ReceiptStateMachine"/>, then changes the status and
    /// records who made the change in one transaction. The receipt row is locked before its status and its submitter are
    /// read, so an action on the same receipt at the same time waits, then is checked against the new status and submitter.
    /// When the receipt is issued, it checks that everything required on a tax receipt is there, freezes the donor's name and
    /// address and the description and date of each food item on the receipt, and takes the next receipt number, all in that
    /// same transaction.
    /// </summary>
    /// <exception cref="ReceiptNotFoundException">The receipt does not exist.</exception>
    /// <exception cref="InvalidReceiptTransitionException">The action is not allowed from the current status.</exception>
    /// <exception cref="InvalidReceiptReasonException">The reason is missing, empty or too long.</exception>
    /// <exception cref="SubmitterCannotApproveException">The employee submitted the receipt and tries to approve it.</exception>
    /// <exception cref="ReceiptDataMissingException">The receipt is issued but a value required on it is missing.</exception>
    public async Task<AppliedReceiptAction> ApplyAsync(
        Guid receiptId,
        ReceiptAction action,
        string? reason,
        ClaimsPrincipal employee,
        CancellationToken cancellationToken = default)
    {
        var user = await FindUserAsync(employee, cancellationToken);

        await using var dbTransaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var receipt = await ReceiptLock.TakeAsync(db, receiptId, cancellationToken);
        var applied = await ApplyLockedAsync(receipt, action, reason, user, cancellationToken);

        await dbTransaction.CommitAsync(cancellationToken);
        return applied;
    }

    /// <summary>
    /// Cancels an issued receipt and creates its replacement in one transaction. The cancelled receipt keeps its number and
    /// stays readable. The replacement starts in Draft with a copy of the food items and their values, refers to the cancelled
    /// receipt, and goes through approval again before it is issued with a new number.
    /// </summary>
    /// <exception cref="ReceiptNotFoundException">The receipt does not exist.</exception>
    /// <exception cref="ReceiptNotReplaceableException">The receipt is not issued.</exception>
    /// <exception cref="InvalidReceiptReasonException">The reason is missing, empty or too long.</exception>
    public async Task<(AppliedReceiptAction Cancellation, Receipt Replacement)> ReplaceAsync(
        Guid receiptId,
        string? reason,
        ClaimsPrincipal employee,
        CancellationToken cancellationToken = default)
    {
        var user = await FindUserAsync(employee, cancellationToken);

        await using var dbTransaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var original = await ReceiptLock.TakeAsync(db, receiptId, cancellationToken);
        if (original.Status != ReceiptStatus.Issued)
        {
            throw new ReceiptNotReplaceableException(receiptId, original.Status);
        }

        var lines = await db.ReceiptItems.AsNoTracking().Where(i => i.ReceiptId == receiptId).ToListAsync(cancellationToken);
        var cancellation = await ApplyLockedAsync(original, ReceiptAction.Cancel, reason, user, cancellationToken);

        var replacement = new Receipt
        {
            DonorId = original.DonorId,
            TotalAmount = original.TotalAmount,
            AdvantageAmount = original.AdvantageAmount,
            ReplacesReceiptId = original.Id,
            Items = [.. lines.Select(line => new ReceiptItem
            {
                FoodItemId = line.FoodItemId,
                DonorId = line.DonorId,
                Quantity = line.Quantity,
                Unit = line.Unit,
                UnitPrice = line.UnitPrice,
                Quality = line.Quality,
                QualityPercent = line.QualityPercent,
            })],
            Events = [new ReceiptEvent { Kind = ReceiptEventKind.Created, UserId = user.Id }],
        };
        db.Receipts.Add(replacement);
        await db.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return (cancellation, replacement);
    }

    private async Task<User> FindUserAsync(ClaimsPrincipal employee, CancellationToken cancellationToken) =>
        await users.FindActiveUserAsync(employee, cancellationToken)
        ?? throw new InvalidOperationException("Only an employee with an active account can change the status of a receipt.");

    /// <summary>
    /// Applies an action to a receipt already locked by the current transaction. The caller commits.
    /// </summary>
    private async Task<AppliedReceiptAction> ApplyLockedAsync(
        Receipt receipt,
        ReceiptAction action,
        string? reason,
        User user,
        CancellationToken cancellationToken)
    {
        var replacesAnotherReceipt = receipt.ReplacesReceiptId is not null;
        var transition = ReceiptStateMachine.GetTransition(receipt.Status, action, replacesAnotherReceipt);
        var savedReason = ReadReason(transition, reason);

        if (transition.ForbiddenToSubmitter && await HasPreparedAsync(receipt.Id, user.Id, cancellationToken))
        {
            throw new SubmitterCannotApproveException(receipt.Id, action);
        }

        if (action == ReceiptAction.Submit && !await db.ReceiptItems.AnyAsync(i => i.ReceiptId == receipt.Id, cancellationToken))
        {
            throw new ReceiptDataMissingException(receipt.Id, ["The receipt has no food item. Add the donated food before submitting the receipt."]);
        }

        var frozen = transition.To == ReceiptStatus.Issued
            ? await FreezeIssueDetailsAsync(receipt, cancellationToken)
            : null;

        var newNumber = frozen is not null
            ? ReceiptNumber.Format(await TakeNextReceiptSequenceAsync(cancellationToken))
            : null;

        await db.Receipts
            .Where(r => r.Id == receipt.Id)
            .ExecuteUpdateAsync(
                setters =>
                {
                    setters.SetProperty(r => r.Status, transition.To);
                    if (newNumber is not null && frozen is not null)
                    {
                        setters.SetProperty(r => r.ReceiptNumber, newNumber);
                        setters.SetProperty(r => r.IssuedAt, DateTimeOffset.UtcNow);
                        setters.SetProperty(r => r.DonorName, frozen.Name);
                        setters.SetProperty(r => r.DonorAddress, frozen.Address);
                        setters.SetProperty(r => r.DonorCity, frozen.City);
                        setters.SetProperty(r => r.DonorProvince, frozen.Province);
                        setters.SetProperty(r => r.DonorPostalCode, frozen.PostalCode);
                    }
                },
                cancellationToken);

        if (transition.To == ReceiptStatus.Cancelled)
        {
            await db.ReceiptItems
                .Where(i => i.ReceiptId == receipt.Id)
                .ExecuteUpdateAsync(i => i.SetProperty(x => x.ReceiptCancelled, true), cancellationToken);
        }

        var change = new ReceiptStatusChange
        {
            ReceiptId = receipt.Id,
            FromStatus = transition.From,
            ToStatus = transition.To,
            ChangedBy = user,
            Reason = savedReason,
        };
        db.ReceiptStatusChanges.Add(change);
        await db.SaveChangesAsync(cancellationToken);

        return new AppliedReceiptAction(
            change,
            newNumber ?? receipt.ReceiptNumber,
            ReceiptStateMachine.AllowedActions(transition.To, replacesAnotherReceipt));
    }

    /// <summary>
    /// Checks that the receipt has everything a tax receipt needs, then copies the description and donation date of each food
    /// item onto its line. Returns the donor's name and address to freeze on the receipt. The lines are written before the
    /// receipt gets its number, because the database refuses any change to the lines of a numbered receipt.
    /// </summary>
    /// <exception cref="ReceiptDataMissingException">A value required on the receipt is missing.</exception>
    private async Task<ReceiptDonor> FreezeIssueDetailsAsync(Receipt receipt, CancellationToken cancellationToken)
    {
        var donor = await db.Donors
            .AsNoTracking()
            .Where(d => d.Id == receipt.DonorId)
            .Select(d => new ReceiptDonor(d.Name, d.Address, d.City, d.Province, d.PostalCode))
            .SingleAsync(cancellationToken);
        donor = new ReceiptDonor(donor.Name?.Trim(), donor.Address?.Trim(), donor.City?.Trim(), donor.Province?.Trim(), donor.PostalCode?.Trim());

        var lines = (await db.ReceiptItems
            .AsNoTracking()
            .Where(i => i.ReceiptId == receipt.Id && !i.ReceiptCancelled)
            .Select(i => new { i.FoodItem.Name, i.FoodItem.DonationDate, i.Quantity, i.Unit, i.UnitPrice, i.QualityPercent })
            .ToListAsync(cancellationToken))
            .Select(i => new ReceiptDocumentLine(
                i.Name,
                i.DonationDate,
                i.Quantity,
                i.Unit,
                i.UnitPrice,
                i.QualityPercent,
                DonationValue.CalculateLine(i.Quantity, i.UnitPrice, i.QualityPercent)))
            .ToList();

        var problems = ReceiptIssueCheck.FindProblems(issuer.Value, donor, lines, receipt.TotalAmount, receipt.AdvantageAmount).ToList();
        if (!await db.ReceiptSignatures.AnyAsync(cancellationToken))
        {
            problems.Add("The signature of the receipts is not configured. Add it with installer/update-database.ps1.");
        }

        if (problems.Count > 0)
        {
            throw new ReceiptDataMissingException(receipt.Id, problems);
        }

        EnsurePrintable(receipt, donor, lines);

        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE receipt_items AS i
            SET description = f.name, donation_date = f.donation_date
            FROM food_items AS f
            WHERE f.id = i.food_item_id AND i.receipt_id = {receipt.Id}
            """,
            cancellationToken);

        return donor;
    }

    /// <summary>
    /// Draws the receipt once before it is issued, so a receipt that cannot be printed, for example because the donor's name
    /// has an emoji, is refused now instead of being frozen and never printable.
    /// </summary>
    /// <exception cref="ReceiptDataMissingException">A text of the receipt cannot be printed.</exception>
    private void EnsurePrintable(Receipt receipt, ReceiptDonor donor, List<ReceiptDocumentLine> lines)
    {
        try
        {
            ReceiptPdfRenderer.Render(new ReceiptDocument(
                ReceiptDocumentKind.Official,
                issuer.Value,
                ReceiptNumber.Format(1),
                ReceiptDocumentService.ToMontrealDate(DateTimeOffset.UtcNow),
                donor,
                lines,
                receipt.TotalAmount,
                receipt.AdvantageAmount,
                null));
        }
        catch (ReceiptTextNotPrintableException e)
        {
            throw new ReceiptDataMissingException(receipt.Id, [e.Message]);
        }
    }

    private static string? ReadReason(ReceiptTransition transition, string? reason)
    {
        if (!transition.RequiresReason)
        {
            return null;
        }

        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new InvalidReceiptReasonException($"A reason is required for {transition.Action}.");
        }

        if (trimmed.Length > ReceiptStatusChange.ReasonMaxLength)
        {
            throw new InvalidReceiptReasonException($"The reason must be {ReceiptStatusChange.ReasonMaxLength} characters or fewer.");
        }

        return trimmed;
    }

    /// <summary>
    /// Adds one to the counter of the series and returns the new value. The UPDATE locks the counter row until the
    /// transaction ends: a receipt issued at the same time waits, then gets the next value, and if this transaction is
    /// rolled back, the counter goes back too, so no number is skipped.
    /// </summary>
    private async Task<int> TakeNextReceiptSequenceAsync(CancellationToken cancellationToken)
    {
        var sequences = await db.Database
            .SqlQuery<int>($"""
                UPDATE receipt_number_counters
                SET last_number = last_number + 1
                WHERE series = {ReceiptNumber.Series}
                RETURNING last_number AS "Value"
                """)
            .ToListAsync(cancellationToken);

        return sequences.Single();
    }

    /// <summary>
    /// Tells whether an employee prepared, corrected or last submitted a receipt. They cannot approve it (PRD: nobody approves a
    /// receipt they prepared).
    /// </summary>
    private async Task<bool> HasPreparedAsync(Guid receiptId, int userId, CancellationToken cancellationToken)
    {
        var events = await db.ReceiptEvents.AsNoTracking().Where(e => e.ReceiptId == receiptId).ToListAsync(cancellationToken);
        var changes = await db.ReceiptStatusChanges.AsNoTracking().Where(c => c.ReceiptId == receiptId).ToListAsync(cancellationToken);
        return HasPrepared(events, changes, userId);
    }

    /// <summary>
    /// Tells whether an employee prepared, corrected or last submitted a receipt, from its audit log.
    /// </summary>
    /// <param name="events">Changes of the content of the receipt.</param>
    /// <param name="changes">Changes of its status.</param>
    /// <param name="userId">Identifier of the employee.</param>
    public static bool HasPrepared(IEnumerable<ReceiptEvent> events, IEnumerable<ReceiptStatusChange> changes, int userId) =>
        events.Any(e => e.UserId == userId)
        || changes.Where(c => c.ToStatus == ReceiptStatus.PendingSupplyApproval).MaxBy(c => c.ChangedAt)?.ChangedByUserId == userId;
}
