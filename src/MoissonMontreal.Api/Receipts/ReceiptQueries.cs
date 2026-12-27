using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MoissonMontreal.Api.Authorization;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Donors;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Pricing;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// What to look for in the receipts. An empty filter matches every receipt.
/// </summary>
/// <param name="Search">Words of the donor name, receipt number or Business Central document.</param>
/// <param name="DonorId">Only the receipts of this donor.</param>
/// <param name="From">Only the receipts issued, or prepared if not issued yet, on or after this day.</param>
/// <param name="To">Only the receipts issued, or prepared if not issued yet, on or before this day.</param>
/// <param name="Statuses">Only the receipts in one of these statuses.</param>
/// <param name="ToApprove">Only the receipts the signed-in employee can approve now.</param>
public record ReceiptFilter(
    string? Search = null,
    Guid? DonorId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    IReadOnlyCollection<ReceiptStatus>? Statuses = null,
    bool ToApprove = false);

/// <summary>
/// Reads the receipts: lists, detail with history, and figures of the home page.
/// </summary>
/// <param name="db">Database context of the request.</param>
/// <param name="users">Finds the app user of the signed-in employee.</param>
/// <param name="issuer">The organization, from the settings.</param>
public class ReceiptQueries(MoissonDbContext db, UserLookupService users, IOptionsSnapshot<ReceiptIssuer> issuer)
{
    /// <summary>
    /// Months after which a price grid without a new price is considered out of date.
    /// </summary>
    public const int PriceGridMaxAgeMonths = 6;

    /// <summary>
    /// Character that makes the next one literal in a search pattern.
    /// </summary>
    private const string LikeEscape = "\\";

    /// <summary>
    /// Reads one page of receipts, most recent first.
    /// </summary>
    /// <param name="filter">What to look for.</param>
    /// <param name="page">Number of the page, starting at 1.</param>
    /// <param name="pageSize">Receipts per page.</param>
    /// <param name="employee">Signed-in employee.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    public async Task<PagedResult<ReceiptSummaryDto>> ListAsync(
        ReceiptFilter filter, int page, int pageSize, ClaimsPrincipal employee, CancellationToken cancellationToken)
    {
        var receipts = await FilterAsync(filter, employee, cancellationToken);
        var totalCount = await receipts.CountAsync(cancellationToken);
        var skip = (long)(page - 1) * pageSize;
        var rows = skip >= totalCount
            ? []
            : await Newest(receipts).Skip((int)skip).Take(pageSize).Select(AsRow).ToListAsync(cancellationToken);
        return new PagedResult<ReceiptSummaryDto>([.. rows.Select(ToSummary)], page, pageSize, totalCount, (totalCount + pageSize - 1) / pageSize);
    }

    /// <summary>
    /// Reads every line of the receipts found, for the CSV export.
    /// </summary>
    /// <param name="filter">What to look for.</param>
    /// <param name="employee">Signed-in employee.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    public async Task<IReadOnlyList<ReceiptExportRow>> ExportAsync(ReceiptFilter filter, ClaimsPrincipal employee, CancellationToken cancellationToken)
    {
        var receipts = Newest(await FilterAsync(filter, employee, cancellationToken));
        var found = await receipts
            .Select(r => new
            {
                r.ReceiptNumber,
                r.Status,
                r.IssuedAt,
                r.ReceiptDate,
                DonorName = r.DonorName ?? r.Donor.Name,
                Replaces = r.ReplacesReceipt!.ReceiptNumber,
                Lines = r.Items.Select(i => new
                {
                    Description = i.Description ?? i.FoodItem.Name,
                    Date = i.DonationDate ?? i.FoodItem.DonationDate,
                    Code = i.FoodItem.BusinessCentralCode,
                    Category = i.FoodItem.CatalogItem!.Category,
                    Document = i.FoodItem.DonationImport!.DocumentNumber,
                    i.Quantity,
                    i.Unit,
                    i.UnitPrice,
                    Quality = i.Quality ?? i.FoodItem.Quality,
                    i.QualityPercent,
                }).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        return
        [
            .. found.SelectMany(r => r.Lines
                .OrderBy(l => l.Date)
                .ThenBy(l => l.Description, StringComparer.Ordinal)
                .Select(l => new ReceiptExportRow(
                    r.ReceiptNumber,
                    r.Status,
                    r.IssuedAt is { } issued ? ReceiptDocumentService.ToMontrealDate(issued) : null,
                    l.Date,
                    r.DonorName,
                    l.Document,
                    l.Code,
                    l.Description,
                    l.Category,
                    l.Quantity,
                    l.Unit,
                    l.UnitPrice,
                    l.Quality,
                    l.QualityPercent,
                    DonationValue.CalculateLine(l.Quantity, l.UnitPrice, l.QualityPercent),
                    r.Replaces))),
        ];
    }

    /// <summary>
    /// Reads a receipt with its food items, its history and what the signed-in employee can do with it.
    /// </summary>
    /// <param name="receiptId">Identifier of the receipt.</param>
    /// <param name="employee">Signed-in employee.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The receipt, or null when it does not exist.</returns>
    public async Task<ReceiptDetailDto?> FindAsync(Guid receiptId, ClaimsPrincipal employee, CancellationToken cancellationToken)
    {
        var row = await db.Receipts.Where(r => r.Id == receiptId).Select(AsRow).SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var user = await FindUserAsync(employee, cancellationToken);
        var receipt = await db.Receipts
            .AsNoTracking()
            .Include(r => r.Donor)
            .Include(r => r.ReplacesReceipt)
            .Include(r => r.Items).ThenInclude(i => i.FoodItem).ThenInclude(f => f.CatalogItem)
            .Include(r => r.Items).ThenInclude(i => i.FoodItem).ThenInclude(f => f.DonationImport)
            .Include(r => r.StatusChanges).ThenInclude(c => c.ChangedBy)
            .Include(r => r.Events).ThenInclude(e => e.User)
            .AsSplitQuery()
            .SingleAsync(r => r.Id == receiptId, cancellationToken);
        var replacedBy = await db.Receipts
            .Where(r => r.ReplacesReceiptId == receiptId)
            .Select(r => (Guid?)r.Id)
            .SingleOrDefaultAsync(cancellationToken);

        var donor = receipt.ReceiptNumber is not null
            ? new ReceiptDonor(receipt.DonorName, receipt.DonorAddress, receipt.DonorCity, receipt.DonorProvince, receipt.DonorPostalCode)
            : new ReceiptDonor(receipt.Donor.Name, receipt.Donor.Address, receipt.Donor.City, receipt.Donor.Province, receipt.Donor.PostalCode);
        var lines = receipt.Items
            .Select(i => new ReceiptLineDto(
                i.FoodItemId,
                i.FoodItem.BusinessCentralCode,
                i.Description ?? i.FoodItem.Name,
                i.FoodItem.CatalogItem?.Category,
                i.DonationDate ?? i.FoodItem.DonationDate,
                i.Quantity,
                i.Unit,
                i.UnitPrice,
                i.FoodItem.PriceEffectiveDate,
                i.Quality ?? i.FoodItem.Quality,
                i.QualityPercent,
                DonationValue.CalculateLine(i.Quantity, i.UnitPrice, i.QualityPercent)))
            .OrderBy(l => l.DonationDate)
            .ThenBy(l => l.Description, ReceiptDocumentService.TextOrder)
            .ThenBy(l => l.FoodItemId)
            .ToList();

        // A status change and an edit never share a moment, except the creation of a replacement, which comes first.
        var history = receipt.Events
            .Select(e => new ReceiptHistoryEntryDto(e.OccurredAt, e.User.DisplayName, e.Kind, e.ItemName, e.OldValues, e.NewValues, null, null, null))
            .Concat(receipt.StatusChanges
                .Select(c => new ReceiptHistoryEntryDto(c.ChangedAt, c.ChangedBy.DisplayName, null, null, null, null, c.FromStatus, c.ToStatus, c.Reason)))
            .OrderBy(h => h.At)
            .ToList();

        var canManage = Can(user, Permissions.ManageReceipts);
        var hasPrepared = ReceiptStatusService.HasPrepared(receipt.Events, receipt.StatusChanges, user.Id);
        var actions = ReceiptStateMachine.AllowedActions(receipt.Status, receipt.ReplacesReceiptId is not null)
            .Select(action => ReceiptStateMachine.GetTransition(receipt.Status, action))
            .Where(transition => Can(user, transition.Permission) && !(transition.ForbiddenToSubmitter && hasPrepared))
            .Select(transition => transition.Action)
            .ToList();

        return new ReceiptDetailDto(
            ToSummary(row),
            donor,
            new ReceiptIssuerDto(
                issuer.Value.LegalName,
                string.Join(", ", new[] { issuer.Value.Address, issuer.Value.City, issuer.Value.Province, issuer.Value.PostalCode }.Where(part => !string.IsNullOrWhiteSpace(part))),
                issuer.Value.RegistrationNumber,
                issuer.Value.PlaceOfIssue),
            lines,
            [.. receipt.Items.Select(i => i.FoodItem.DonationImport?.DocumentNumber).OfType<string>().Distinct().Order(StringComparer.Ordinal)],
            receipt.ReplacesReceipt?.ReceiptNumber,
            replacedBy,
            history,
            actions,
            canManage && receipt.Status == ReceiptStatus.Draft,
            canManage && (receipt.Status != ReceiptStatus.Cancelled || receipt.ReceiptNumber is not null));
    }

    /// <summary>
    /// Computes the figures of the home page, for the current month in Montreal time.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    public async Task<DashboardDto> GetDashboardAsync(CancellationToken cancellationToken)
    {
        var today = ReceiptDocumentService.ToMontrealDate(DateTimeOffset.UtcNow);
        var firstDay = new DateOnly(today.Year, today.Month, 1);
        var nextMonth = firstDay.AddMonths(1);
        var month = await db.Receipts
            .Where(r => r.Status != ReceiptStatus.Cancelled
                && r.Items.Any()
                && r.Items.Max(i => i.FoodItem.DonationDate) >= firstDay
                && r.Items.Max(i => i.FoodItem.DonationDate) < nextMonth)
            .Select(r => new { r.TotalAmount, Weight = r.Items.Where(i => i.QualityPercent > 0).Sum(i => i.Quantity) })
            .ToListAsync(cancellationToken);
        var latestPrice = await db.Prices
            .Where(p => p.EffectiveDate <= today)
            .MaxAsync(p => (DateOnly?)p.EffectiveDate, cancellationToken);
        return new DashboardDto(
            month.Count,
            month.Sum(r => r.TotalAmount),
            month.Sum(r => r.Weight),
            latestPrice is null || latestPrice < today.AddMonths(-PriceGridMaxAgeMonths));
    }

    /// <summary>
    /// Computes the activity of a donor. A donation is a Business Central document, or the food typed by hand for one day.
    /// </summary>
    /// <param name="donorId">Identifier of the donor.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The activity, or null when the donor does not exist.</returns>
    public async Task<DonorActivityDto?> GetDonorActivityAsync(Guid donorId, CancellationToken cancellationToken)
    {
        if (!await db.Donors.AnyAsync(d => d.Id == donorId, cancellationToken))
        {
            return null;
        }

        var donations = await db.FoodItems
            .Where(f => f.DonorId == donorId)
            .Select(f => new { f.DonationDate, Document = f.DonationImport == null ? null : f.DonationImport.DocumentNumber })
            .Distinct()
            .CountAsync(cancellationToken);
        var issued = db.Receipts.Where(r => r.DonorId == donorId && r.Status == ReceiptStatus.Issued);
        return new DonorActivityDto(
            donations,
            await issued.CountAsync(cancellationToken),
            await issued.SumAsync(r => r.TotalAmount, cancellationToken));
    }

    /// <summary>
    /// Applies the filter to the receipts.
    /// </summary>
    private async Task<IQueryable<Receipt>> FilterAsync(ReceiptFilter filter, ClaimsPrincipal employee, CancellationToken cancellationToken)
    {
        var receipts = db.Receipts.AsNoTracking();
        if (filter.DonorId is { } donorId)
        {
            receipts = receipts.Where(r => r.DonorId == donorId);
        }

        if (filter.From is { } from)
        {
            var start = ReceiptDocumentService.StartOfMontrealDay(from);
            receipts = receipts.Where(r => r.IssuedAt != null ? r.IssuedAt >= start : r.ReceiptDate >= from);
        }

        if (filter.To is { } to && to < DateOnly.MaxValue)
        {
            var end = ReceiptDocumentService.StartOfMontrealDay(to.AddDays(1));
            receipts = receipts.Where(r => r.IssuedAt != null ? r.IssuedAt < end : r.ReceiptDate <= to);
        }

        if (filter.Statuses is { Count: > 0 } statuses)
        {
            receipts = receipts.Where(r => statuses.Contains(r.Status));
        }

        var search = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            var text = $"%{Escape(search)}%";
            var words = DonorSearch.Words(search).Select(word => $"%{Escape(word)}%").ToArray();
            receipts = receipts.Where(r =>
                EF.Functions.ILike(r.ReceiptNumber!, text, LikeEscape)
                || EF.Functions.ILike(r.DonorName!, text, LikeEscape)
                || (words.Length > 0 && words.All(word => EF.Functions.Like(r.Donor.SearchName, word, LikeEscape)))
                || r.Items.Any(i => EF.Functions.ILike(i.FoodItem.DonationImport!.DocumentNumber, text, LikeEscape)));
        }

        if (filter.ToApprove)
        {
            var user = await FindUserAsync(employee, cancellationToken);
            var userId = user.Id;
            var approvable = ReceiptStateMachine.Transitions
                .Where(t => t.ForbiddenToSubmitter && Can(user, t.Permission))
                .Select(t => t.From)
                .ToArray();
            receipts = receipts.Where(r => approvable.Contains(r.Status)
                && !r.Events.Any(e => e.UserId == userId)
                && r.StatusChanges
                    .Where(c => c.ToStatus == ReceiptStatus.PendingSupplyApproval)
                    .OrderByDescending(c => c.ChangedAt)
                    .Select(c => c.ChangedByUserId)
                    .FirstOrDefault() != userId);
        }

        return receipts;
    }

    /// <summary>
    /// Sorts receipts by the moment they were issued, or prepared if not issued yet, most recent first.
    /// </summary>
    private static IQueryable<Receipt> Newest(IQueryable<Receipt> receipts) =>
        receipts.OrderByDescending(r => r.IssuedAt ?? r.CreatedAt).ThenBy(r => r.Id);

    /// <summary>
    /// Makes the wildcards of a search pattern literal.
    /// </summary>
    private static string Escape(string text) => text
        .Replace(LikeEscape, LikeEscape + LikeEscape)
        .Replace("%", LikeEscape + "%")
        .Replace("_", LikeEscape + "_");

    /// <summary>
    /// Tells whether the role of an employee has a permission.
    /// </summary>
    private static bool Can(User user, string permission) => Permissions.AllowedRoles[permission].Contains(user.Role.Code);

    /// <summary>
    /// Finds the app user of the signed-in employee.
    /// </summary>
    private async Task<User> FindUserAsync(ClaimsPrincipal employee, CancellationToken cancellationToken) =>
        await users.FindActiveUserAsync(employee, cancellationToken)
        ?? throw new InvalidOperationException("Only an employee with an active account can read the receipts.");

    /// <summary>
    /// Columns read for a receipt of a list.
    /// </summary>
    private sealed record Row(
        Guid Id,
        Guid DonorId,
        string DonorName,
        ReceiptStatus Status,
        bool WasRefused,
        string? ReceiptNumber,
        DateTimeOffset? IssuedAt,
        DateOnly ReceiptDate,
        DateOnly? DonationDate,
        decimal TotalAmount,
        decimal WeightKg,
        int LineCount,
        string? PreparedBy);

    /// <summary>
    /// Reads the columns of a list inside the database query.
    /// </summary>
    private static readonly System.Linq.Expressions.Expression<Func<Receipt, Row>> AsRow = r => new Row(
        r.Id,
        r.DonorId,
        r.DonorName ?? r.Donor.Name,
        r.Status,
        r.Status == ReceiptStatus.Draft && r.StatusChanges.Any(c => c.ToStatus == ReceiptStatus.Draft),
        r.ReceiptNumber,
        r.IssuedAt,
        r.ReceiptDate,
        r.Items.Max(i => (DateOnly?)(i.DonationDate ?? i.FoodItem.DonationDate)),
        r.TotalAmount,
        r.Items.Where(i => i.QualityPercent > 0).Sum(i => i.Quantity),
        r.Items.Count,
        r.Events.Where(e => e.Kind == ReceiptEventKind.Created).OrderBy(e => e.OccurredAt).Select(e => e.User.DisplayName).FirstOrDefault());

    /// <summary>
    /// Turns the columns into the shape returned by the API, with the date in Montreal time.
    /// </summary>
    private static ReceiptSummaryDto ToSummary(Row r) => new(
        r.Id,
        r.DonorId,
        r.DonorName,
        r.Status,
        r.WasRefused,
        r.ReceiptNumber,
        r.IssuedAt is { } issued ? ReceiptDocumentService.ToMontrealDate(issued) : r.ReceiptDate,
        r.DonationDate,
        r.TotalAmount,
        r.WeightKg,
        r.LineCount,
        r.PreparedBy);
}

/// <summary>
/// One line of the CSV export.
/// </summary>
public record ReceiptExportRow(
    string? ReceiptNumber,
    ReceiptStatus Status,
    DateOnly? IssueDate,
    DateOnly DonationDate,
    string DonorName,
    string? Document,
    string? Code,
    string Description,
    string? Category,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    string QualityClass,
    decimal QualityPercent,
    decimal Value,
    string? ReplacesReceiptNumber);
