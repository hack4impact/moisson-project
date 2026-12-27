using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MoissonMontreal.Api.Authorization;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Api.Donations;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Pricing;
using MoissonMontreal.Core.Receipts;
using Npgsql;

namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Prepares receipts and corrects them while they are drafts. Every change is written to the audit log in the same transaction.
/// </summary>
/// <param name="db">Database context of the request.</param>
/// <param name="users">Finds the app user of the signed-in employee.</param>
public class ReceiptDraftService(MoissonDbContext db, UserLookupService users)
{
    /// <summary>
    /// Largest quantity of one line, far above any real donation. It keeps a typing mistake out of the totals.
    /// </summary>
    public const decimal MaxQuantity = 9_999_999.99m;

    /// <summary>
    /// Most food items in a donation typed by hand.
    /// </summary>
    public const int MaxManualLines = 200;

    /// <summary>
    /// Largest total the receipts table can hold.
    /// </summary>
    private const decimal MaxTotal = 9_999_999_999.99m;

    /// <summary>
    /// Prepares a receipt from every food item of the Business Central document of an import that is not on a receipt yet.
    /// When the document already has a draft, its new food items are added to it, so a file imported again after a correction
    /// does not end up on two receipts.
    /// </summary>
    /// <param name="importId">Identifier of the import.</param>
    /// <param name="employee">Signed-in employee.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>Identifier of the draft, or null when the import does not exist.</returns>
    public async Task<Guid?> PrepareFromImportAsync(Guid importId, ClaimsPrincipal employee, CancellationToken cancellationToken = default)
    {
        var user = await FindUserAsync(employee, cancellationToken);
        var import = await db.DonationImports.AsNoTracking().SingleOrDefaultAsync(i => i.Id == importId, cancellationToken);
        if (import is null)
        {
            return null;
        }

        if (import.DonorId is not { } donorId)
        {
            throw new NothingToReceiptException();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Two employees preparing the same document wait for each other, so it never gets two drafts.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({import.DocumentNumber}, 0))", cancellationToken);

        var free = await db.FoodItems
            .AsNoTracking()
            .Where(f => f.DonorId == donorId
                && f.DonationImport!.DocumentNumber == import.DocumentNumber
                && f.DonationDate == import.DonationDate
                && f.Value != null
                && !db.ReceiptItems.Any(i => i.FoodItemId == f.Id && !i.ReceiptCancelled))
            .OrderBy(f => f.SourceKey)
            .ToListAsync(cancellationToken);

        var draftId = await db.Receipts
            .Where(r => r.Status == ReceiptStatus.Draft
                && r.ReplacesReceiptId == null
                && r.DonorId == donorId
                && r.Items.Any(i => i.FoodItem.DonationImport!.DocumentNumber == import.DocumentNumber
                    && i.FoodItem.DonationDate == import.DonationDate))
            .OrderBy(r => r.CreatedAt)
            .Select(r => (Guid?)r.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (draftId is { } existing && (await ReceiptLock.TakeAsync(db, existing, cancellationToken)).Status == ReceiptStatus.Draft)
        {
            // A food item someone took off this draft on purpose does not come back.
            var removed = await db.ReceiptEvents
                .Where(e => e.ReceiptId == existing && e.Kind == ReceiptEventKind.LineRemoved && e.FoodItemId != null)
                .Select(e => e.FoodItemId!.Value)
                .ToListAsync(cancellationToken);
            foreach (var foodItem in free.Where(f => !removed.Contains(f.Id)))
            {
                db.ReceiptItems.Add(ToLine(foodItem, existing));
                Log(existing, ReceiptEventKind.LineAdded, user, foodItem.Id, foodItem.Name, null, Describe(foodItem));
            }

            await db.SaveChangesAsync(cancellationToken);
            await UpdateTotalAsync(existing, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return existing;
        }

        if (free.Count == 0)
        {
            throw new NothingToReceiptException();
        }

        var receipt = await AddReceiptAsync(donorId, free, user, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return receipt.Id;
    }

    /// <summary>
    /// Saves a donation typed by hand and prepares its receipt. Each line is valued with the price in effect on the donation date.
    /// </summary>
    /// <param name="request">The donation.</param>
    /// <param name="employee">Signed-in employee.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>Identifier of the draft.</returns>
    /// <exception cref="InvalidDonationException">A field is missing or refused.</exception>
    public async Task<Guid> CreateManualAsync(ManualDonationRequest request, ClaimsPrincipal employee, CancellationToken cancellationToken = default)
    {
        var user = await FindUserAsync(employee, cancellationToken);
        var errors = new Dictionary<string, string[]>();

        if (request.DonorId is not { } donorId)
        {
            errors[nameof(request.DonorId)] = ["DonorId is required."];
        }
        else if (!await db.Donors.AnyAsync(d => d.Id == donorId, cancellationToken))
        {
            errors[nameof(request.DonorId)] = ["This donor does not exist."];
        }

        if (request.DonationDate is not { } date)
        {
            errors[nameof(request.DonationDate)] = ["DonationDate is required."];
        }
        else if (date > ReceiptDocumentService.ToMontrealDate(DateTimeOffset.UtcNow))
        {
            errors[nameof(request.DonationDate)] = ["DonationDate cannot be in the future."];
        }

        if (request.Lines is not { Count: > 0 and <= MaxManualLines } lines)
        {
            errors[nameof(request.Lines)] = [$"A donation must have between 1 and {MaxManualLines} food items."];
        }

        if (errors.Count > 0)
        {
            throw new InvalidDonationException(errors);
        }

        var ids = request.Lines!.Where(l => l?.CatalogItemId is not null).Select(l => l.CatalogItemId!.Value).Distinct().ToList();
        var items = await db.CatalogItems
            .AsNoTracking()
            .Include(c => c.Prices)
            .Where(c => ids.Contains(c.Id) && c.IsActive)
            .ToDictionaryAsync(c => c.Id, cancellationToken);
        var classes = await db.QualityClasses.AsNoTracking().ToDictionaryAsync(q => q.Code, cancellationToken);

        var foodItems = new List<FoodItem>();
        for (var i = 0; i < request.Lines!.Count; i++)
        {
            var line = request.Lines[i];
            var prefix = $"{nameof(request.Lines)}[{i}].";
            if (line?.CatalogItemId is not { } itemId || !items.TryGetValue(itemId, out var item))
            {
                errors[prefix + nameof(line.CatalogItemId)] = ["Choose an item of the price grid."];
                continue;
            }

            var (quantity, qualityClass, percent) = ReadLine(line.Quantity, line.QualityClass, line.QualityPercent, classes, prefix, errors);
            if (!string.Equals(item.Unit.Trim(), DonationImporter.PriceUnit, StringComparison.OrdinalIgnoreCase))
            {
                errors[prefix + nameof(line.CatalogItemId)] = [$"Prices are per kg, but this item is in {item.Unit}."];
                continue;
            }

            var price = PriceHistory.FindPriceInEffect(item.Prices, request.DonationDate!.Value);
            if (price is null)
            {
                errors[prefix + nameof(line.CatalogItemId)] = ["This item has no price on the donation date."];
                continue;
            }

            if (qualityClass is null)
            {
                continue;
            }

            foodItems.Add(new FoodItem
            {
                DonorId = request.DonorId!.Value,
                Name = item.Name,
                Quantity = quantity,
                Unit = item.Unit,
                DonationDate = request.DonationDate.Value,
                Quality = qualityClass.Code,
                CatalogItemId = item.Id,
                BusinessCentralCode = item.BusinessCentralCode,
                UnitPrice = price.UnitPrice,
                PriceEffectiveDate = price.EffectiveDate,
                QualityPercent = percent,
                Value = DonationValue.CalculateLine(quantity, price.UnitPrice, percent),
            });
        }

        if (errors.Count == 0 && foodItems.Sum(f => f.Value ?? 0m) > MaxTotal)
        {
            errors[nameof(request.Lines)] = ["The total of the donation is too large."];
        }

        if (errors.Count > 0)
        {
            throw new InvalidDonationException(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.FoodItems.AddRange(foodItems);
        await db.SaveChangesAsync(cancellationToken);
        var receipt = await AddReceiptAsync(request.DonorId!.Value, foodItems, user, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return receipt.Id;
    }

    /// <summary>
    /// Corrects the quantity and the quality of a food item of a draft. The price stays the one frozen when the food was valued.
    /// </summary>
    /// <param name="receiptId">Identifier of the receipt.</param>
    /// <param name="foodItemId">Identifier of the food item.</param>
    /// <param name="request">Corrected values.</param>
    /// <param name="employee">Signed-in employee.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>False when the food item is not on this receipt.</returns>
    public async Task<bool> UpdateLineAsync(
        Guid receiptId, Guid foodItemId, ReceiptLineRequest request, ClaimsPrincipal employee, CancellationToken cancellationToken = default)
    {
        var user = await FindUserAsync(employee, cancellationToken);
        var classes = await db.QualityClasses.AsNoTracking().ToDictionaryAsync(q => q.Code, cancellationToken);
        var errors = new Dictionary<string, string[]>();
        var (quantity, qualityClass, percent) = ReadLine(request.Quantity, request.QualityClass, request.QualityPercent, classes, string.Empty, errors);
        if (errors.Count > 0)
        {
            throw new InvalidDonationException(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockDraftAsync(receiptId, cancellationToken);
        var line = await FindLineAsync(receiptId, foodItemId, cancellationToken);
        if (line is null)
        {
            return false;
        }

        var before = Describe(line.Quantity, line.Unit, line.Quality ?? line.FoodItem.Quality, line.QualityPercent);
        var after = Describe(quantity, line.Unit, qualityClass!.Code, percent);
        if (before == after)
        {
            return true;
        }

        line.Quantity = quantity;
        line.Quality = qualityClass.Code;
        line.QualityPercent = percent;
        line.FoodItem.Quantity = quantity;
        line.FoodItem.Quality = qualityClass.Code;
        if (line.FoodItem.UnitPrice is { } frozenPrice)
        {
            line.FoodItem.QualityPercent = percent;
            line.FoodItem.Value = DonationValue.CalculateLine(quantity, frozenPrice, percent);
        }

        Log(receiptId, ReceiptEventKind.LineChanged, user, foodItemId, line.FoodItem.Name, before, after);
        await db.SaveChangesAsync(cancellationToken);
        await UpdateTotalAsync(receiptId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Takes a food item off a draft. The food item itself is kept, and can go on another receipt.
    /// </summary>
    /// <param name="receiptId">Identifier of the receipt.</param>
    /// <param name="foodItemId">Identifier of the food item.</param>
    /// <param name="employee">Signed-in employee.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>False when the food item is not on this receipt.</returns>
    public async Task<bool> RemoveLineAsync(Guid receiptId, Guid foodItemId, ClaimsPrincipal employee, CancellationToken cancellationToken = default)
    {
        var user = await FindUserAsync(employee, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockDraftAsync(receiptId, cancellationToken);
        var line = await FindLineAsync(receiptId, foodItemId, cancellationToken);
        if (line is null)
        {
            return false;
        }

        db.ReceiptItems.Remove(line);
        Log(
            receiptId,
            ReceiptEventKind.LineRemoved,
            user,
            foodItemId,
            line.FoodItem.Name,
            Describe(line.Quantity, line.Unit, line.Quality ?? line.FoodItem.Quality, line.QualityPercent),
            null);
        await db.SaveChangesAsync(cancellationToken);
        await UpdateTotalAsync(receiptId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Reads the quantity, the class and the percentage of a line, and lists what is refused. The class is null when something is.
    /// </summary>
    private static (decimal Quantity, QualityClass? Class, decimal Percent) ReadLine(
        decimal? quantity,
        string? classCode,
        decimal? percent,
        Dictionary<string, QualityClass> classes,
        string prefix,
        Dictionary<string, string[]> errors)
    {
        var errorsBefore = errors.Count;
        if (quantity is not > 0 or > MaxQuantity || decimal.Round(quantity.Value, 2) != quantity.Value)
        {
            errors[prefix + nameof(ReceiptLineRequest.Quantity)] =
                [$"Quantity must be greater than 0, at most {MaxQuantity.ToString(CultureInfo.InvariantCulture)}, with at most 2 decimals."];
        }

        if (classCode is null || !classes.TryGetValue(classCode.Trim(), out var qualityClass))
        {
            errors[prefix + nameof(ReceiptLineRequest.QualityClass)] = ["QualityClass must be a quality class that exists."];
            return (quantity ?? 0m, null, 0m);
        }

        var used = percent ?? qualityClass.Percentage;
        if (!DonationValue.IsPercentageAllowed(qualityClass, used) || decimal.Round(used, 2) != used)
        {
            errors[prefix + nameof(ReceiptLineRequest.QualityPercent)] =
            [
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The percentage of class {qualityClass.Code} must be between {qualityClass.MinPercentage:0.##} and {qualityClass.MaxPercentage:0.##}, with at most 2 decimals."),
            ];
        }

        return errors.Count == errorsBefore ? (quantity!.Value, qualityClass, used) : (0m, null, 0m);
    }

    /// <summary>
    /// Adds a draft with these food items, and logs who prepared it.
    /// </summary>
    private async Task<Receipt> AddReceiptAsync(Guid donorId, List<FoodItem> foodItems, User user, CancellationToken cancellationToken)
    {
        var receipt = new Receipt
        {
            DonorId = donorId,
            TotalAmount = foodItems.Sum(f => f.Value ?? 0m),
            Items = [.. foodItems.Select(f => ToLine(f, Guid.Empty))],
            Events = [new ReceiptEvent { Kind = ReceiptEventKind.Created, UserId = user.Id }],
        };
        db.Receipts.Add(receipt);
        await db.SaveChangesAsync(cancellationToken);
        return receipt;
    }

    /// <summary>
    /// Copies onto a receipt line everything used to value a food item.
    /// </summary>
    private static ReceiptItem ToLine(FoodItem foodItem, Guid receiptId) => new()
    {
        ReceiptId = receiptId,
        DonorId = foodItem.DonorId,
        FoodItemId = foodItem.Id,
        Quantity = foodItem.Quantity,
        Unit = foodItem.Unit,
        UnitPrice = foodItem.UnitPrice!.Value,
        Quality = foodItem.Quality,
        QualityPercent = foodItem.QualityPercent!.Value,
    };

    /// <summary>
    /// Saves the total again as the sum of the rounded lines.
    /// </summary>
    private async Task UpdateTotalAsync(Guid receiptId, CancellationToken cancellationToken)
    {
        var lines = await db.ReceiptItems
            .Where(i => i.ReceiptId == receiptId)
            .Select(i => new DonationLine(i.Quantity, i.UnitPrice, i.QualityPercent))
            .ToListAsync(cancellationToken);
        var total = DonationValue.CalculateTotal(lines);
        if (total > MaxTotal)
        {
            throw new InvalidDonationException(new Dictionary<string, string[]>
            {
                [nameof(ReceiptLineRequest.Quantity)] = ["The total of the donation is too large."],
            });
        }

        await db.Receipts
            .Where(r => r.Id == receiptId)
            .ExecuteUpdateAsync(
                r => r.SetProperty(x => x.TotalAmount, total)
                    .SetProperty(x => x.AdvantageAmount, x => x.AdvantageAmount > total ? total : x.AdvantageAmount),
                cancellationToken);
    }

    /// <summary>
    /// Locks a receipt and refuses it when it is no longer a draft.
    /// </summary>
    private async Task LockDraftAsync(Guid receiptId, CancellationToken cancellationToken)
    {
        var receipt = await ReceiptLock.TakeAsync(db, receiptId, cancellationToken);
        if (receipt.Status != ReceiptStatus.Draft)
        {
            throw new ReceiptNotEditableException(receiptId, receipt.Status);
        }
    }

    /// <summary>
    /// Reads a line of a receipt with its food item, ready to be changed.
    /// </summary>
    private Task<ReceiptItem?> FindLineAsync(Guid receiptId, Guid foodItemId, CancellationToken cancellationToken) =>
        db.ReceiptItems
            .Include(i => i.FoodItem)
            .SingleOrDefaultAsync(i => i.ReceiptId == receiptId && i.FoodItemId == foodItemId, cancellationToken);

    /// <summary>
    /// Adds an entry to the audit log. It is saved with the change it describes.
    /// </summary>
    private void Log(Guid receiptId, ReceiptEventKind kind, User user, Guid? foodItemId, string? itemName, string? before, string? after) =>
        db.ReceiptEvents.Add(new ReceiptEvent
        {
            ReceiptId = receiptId,
            Kind = kind,
            UserId = user.Id,
            FoodItemId = foodItemId,
            ItemName = itemName,
            OldValues = before,
            NewValues = after,
        });

    /// <summary>
    /// Describes the values of a food item for the audit log.
    /// </summary>
    private static string Describe(FoodItem foodItem) =>
        Describe(foodItem.Quantity, foodItem.Unit, foodItem.Quality, foodItem.QualityPercent!.Value);

    /// <summary>
    /// Describes the values of a line for the audit log, such as "12.5 KG, B, 50 %".
    /// </summary>
    private static string Describe(decimal quantity, string unit, string quality, decimal percent) =>
        string.Create(CultureInfo.InvariantCulture, $"{quantity:0.##} {unit}, {quality}, {percent:0.##} %");

    /// <summary>
    /// Finds the app user of the signed-in employee.
    /// </summary>
    private async Task<User> FindUserAsync(ClaimsPrincipal employee, CancellationToken cancellationToken) =>
        await users.FindActiveUserAsync(employee, cancellationToken)
        ?? throw new InvalidOperationException("Only an employee with an active account can prepare a receipt.");

    /// <summary>
    /// Tells whether a save was refused because a food item went on another receipt in the meantime.
    /// </summary>
    /// <param name="exception">Error of the save.</param>
    public static bool IsFoodItemTaken(DbUpdateException exception) =>
        exception.InnerException is PostgresException { ConstraintName: "ix_receipt_items_food_item_id" };
}
