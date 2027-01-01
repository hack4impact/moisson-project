using System.Security.Claims;

using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Authorization;
using MoissonMontreal.Api.Catalog;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Api.Data.Configurations;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Pricing;

using Npgsql;

namespace MoissonMontreal.Api.Donations;

/// <summary>
/// Turns the rows of a Business Central file into donations.
/// </summary>
/// <param name="db">Database context of the request.</param>
/// <param name="users">Service that finds the app account of the employee.</param>
/// <param name="mappings">Service that finds the catalog item of a Business Central item.</param>
public class DonationImporter(MoissonDbContext db, UserLookupService users, BcItemMappingService mappings)
{
    /// <summary>
    /// Unit of every price in the grid (issue #28). A line counted in another unit, such as CA (case), is read with its
    /// weight by <see cref="DonationExportReader"/>. Without a weight, it is rejected instead of being valued with a price per kg.
    /// </summary>
    public const string PriceUnit = "KG";

    /// <summary>
    /// Turns the valid lines of a Business Central export into donations and records the import with its errors.
    /// Each line is resolved through its confirmed mapping and valued with <see cref="DonationValue"/> at the price in effect
    /// on the donation date; the price and percentage used are copied into the line. A line that is already imported (same
    /// source key) is skipped, so overlapping files never create a donation twice. Invalid lines are rejected and reported,
    /// the valid ones are imported. Everything is saved in one transaction: if anything fails, nothing is kept.
    /// </summary>
    /// <exception cref="DuplicateDonationImportException">The same file was already imported and the import is not confirmed.</exception>
    /// <exception cref="ConcurrentDonationImportException">Someone imported the same lines at the same time.</exception>
    public async Task<DonationImport> ImportAsync(
        DonationImportRequest request,
        ClaimsPrincipal employee,
        CancellationToken cancellationToken = default)
    {
        var user = await users.FindActiveUserAsync(employee, cancellationToken)
            ?? throw new InvalidOperationException("Only an employee with an active account can import donations.");

        if (!request.ConfirmDuplicate)
        {
            var previous = await db.DonationImports
                .Where(i => i.FileSha256 == request.FileSha256)
                .OrderBy(i => i.ImportedAt)
                .Select(i => new { i.Id, i.ImportedAt, i.ImportedBy.DisplayName })
                .FirstOrDefaultAsync(cancellationToken);
            if (previous is not null)
            {
                throw new DuplicateDonationImportException(previous.Id, previous.ImportedAt, previous.DisplayName);
            }
        }

        var donorCode = request.DonorCode.Trim();
        var documentNumber = request.DocumentNumber.Trim();
        var donor = await db.Donors.SingleOrDefaultAsync(d => d.BusinessCentralCode == donorCode, cancellationToken);
        var lines = request.Export.Lines;

        var itemMappings = await mappings.ResolveAsync(lines.Select(l => l.ItemCode), cancellationToken);
        var qualityClasses = await db.QualityClasses.ToDictionaryAsync(q => q.Code, cancellationToken);
        var catalogItemIds = itemMappings.Values.Select(m => m.CatalogItemId).Distinct().ToList();
        var prices = (await db.Prices
                .AsNoTracking()
                .Where(p => catalogItemIds.Contains(p.CatalogItemId))
                .ToListAsync(cancellationToken))
            .ToLookup(p => p.CatalogItemId);
        var sourceKeys = lines.Select(l => SourceKey(documentNumber, l)).ToList();
        var alreadyImported = (await db.FoodItems
                .Where(f => f.SourceKey != null && sourceKeys.Contains(f.SourceKey))
                .Select(f => f.SourceKey!)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var import = new DonationImport
        {
            FileName = request.FileName,
            FileSha256 = request.FileSha256,
            DocumentNumber = documentNumber,
            DonorCode = donorCode,
            DonorId = donor?.Id,
            DonationDate = request.DonationDate,
            ImportedByUserId = user.Id,
            RowsRead = request.Export.RowsRead,
        };

        var errors = request.Export.Errors.ToList();
        foreach (var line in lines)
        {
            var sourceKey = SourceKey(documentNumber, line);
            if (alreadyImported.Contains(sourceKey))
            {
                import.RowsAlreadyImported++;
                continue;
            }

            if (donor is null)
            {
                errors.Add(Error(line, DonationImportErrorCode.UnknownDonor, $"No donor has the Business Central code {donorCode}. Add the code to the donor's profile, then import the file again."));
                continue;
            }

            var lineError = Value(line, itemMappings, qualityClasses, prices, request.DonationDate, out var foodItem);
            if (lineError is not null)
            {
                errors.Add(lineError);
                continue;
            }

            foodItem!.DonorId = donor.Id;
            foodItem.SourceKey = sourceKey;
            import.FoodItems.Add(foodItem);
            alreadyImported.Add(sourceKey);
        }

        import.RowsImported = import.FoodItems.Count;
        import.RowsRejected = errors.Count;
        import.TotalValue = import.FoodItems.Sum(f => f.Value ?? 0m);
        import.Status = import.RowsImported == 0
            ? DonationImportStatus.NothingImported
            : errors.Count == 0 ? DonationImportStatus.Imported : DonationImportStatus.ImportedWithErrors;
        foreach (var error in errors.OrderBy(e => e.RowNumber))
        {
            import.Errors.Add(new DonationImportError
            {
                RowNumber = error.RowNumber,
                Code = error.Code,
                Message = Truncate(error.Message, DonationImportError.MessageMaxLength),
                BusinessCentralCode = error.BusinessCentralCode,
                Description = error.Description is null ? null : Truncate(error.Description, DonationImportError.DescriptionMaxLength),
                Unit = error.Unit is null ? null : Truncate(error.Unit, DonationImportError.UnitMaxLength),
            });
        }

        db.DonationImports.Add(import);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { ConstraintName: FoodItemConfiguration.SourceKeyIndex })
        {
            throw new ConcurrentDonationImportException(exception);
        }

        await transaction.CommitAsync(cancellationToken);
        return import;
    }

    private static DonationImportErrorDto? Value(
        DonationExportLine line,
        IReadOnlyDictionary<string, BcItemMapping> itemMappings,
        IReadOnlyDictionary<string, QualityClass> qualityClasses,
        ILookup<Guid, Price> prices,
        DateOnly donationDate,
        out FoodItem? foodItem)
    {
        foodItem = null;
        if (!itemMappings.TryGetValue(line.ItemCode, out var mapping))
        {
            return Error(line, DonationImportErrorCode.UnmappedItem, $"The Business Central item {line.ItemCode} is not matched to a catalog item yet. Confirm its mapping, then import the file again.");
        }

        var catalogItem = mapping.CatalogItem;
        if (!catalogItem.IsActive)
        {
            return Error(line, DonationImportErrorCode.InactiveCatalogItem, $"The Business Central item {line.ItemCode} is matched to {catalogItem.Name}, which is no longer in the price grid. Review its mapping.");
        }

        if (!string.Equals(line.Unit.Trim(), PriceUnit, StringComparison.OrdinalIgnoreCase))
        {
            return Error(line, DonationImportErrorCode.UnitMismatch, $"The line is in {line.Unit}, but prices are per kg, and the line has no weight in the {DonationExportReader.WeightHeader} column.");
        }

        if (!string.Equals(line.Unit.Trim(), catalogItem.Unit.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Error(line, DonationImportErrorCode.UnitMismatch, $"The line is in {line.Unit}, but the price of {catalogItem.Name} is per {catalogItem.Unit}.");
        }

        BusinessCentralQuality.TryGetQualityClass(line.Quality, out var qualityCode);
        var qualityClass = qualityClasses[qualityCode];
        var price = PriceHistory.FindPriceInEffect(prices[catalogItem.Id], donationDate);
        if (price is null)
        {
            return Error(line, DonationImportErrorCode.NoPriceOnDate, $"{catalogItem.Name} has no price on {donationDate:yyyy-MM-dd}, so the donation cannot be valued.");
        }

        foodItem = new FoodItem
        {
            Name = line.Description.Length > 0 ? line.Description : catalogItem.Name,
            Quantity = line.Quantity,
            Unit = line.Unit,
            DonationDate = donationDate,
            Quality = qualityClass.Code,
            CatalogItemId = catalogItem.Id,
            BusinessCentralCode = line.ItemCode,
            UnitPrice = price.UnitPrice,
            PriceEffectiveDate = price.EffectiveDate,
            QualityPercent = qualityClass.Percentage,
            Value = DonationValue.CalculateLine(line.Quantity, price.UnitPrice, qualityClass.Percentage),
        };
        return null;
    }

    private static string SourceKey(string documentNumber, DonationExportLine line) =>
        Truncate($"{documentNumber}/{line.LineKey}", FoodItemConfiguration.SourceKeyMaxLength);

    private static DonationImportErrorDto Error(DonationExportLine line, DonationImportErrorCode code, string message) =>
        new(line.RowNumber, code, message, line.ItemCode, line.Description.Length > 0 ? line.Description : null, line.Unit);

    private static string Truncate(string text, int maxLength) => text.Length <= maxLength ? text : text[..maxLength];
}
