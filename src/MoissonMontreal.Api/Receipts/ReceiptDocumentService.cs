using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Pricing;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Builds the PDF of a receipt. An issued or cancelled receipt is printed only from what was frozen on it when it was issued,
/// so a later change to the donor profile or to the food items never changes it. A receipt not issued yet is printed as a
/// preview from the current donor profile and food items, with no number, so it can be checked before it is issued.
/// </summary>
public class ReceiptDocumentService(MoissonDbContext db, IOptionsSnapshot<ReceiptIssuer> issuer)
{
    private static readonly TimeZoneInfo Montreal = FindMontrealTimeZone();

    /// <summary>
    /// Returns the receipt number, or null for a preview, and the PDF of the receipt.
    /// </summary>
    /// <exception cref="ReceiptNotFoundException">The receipt does not exist.</exception>
    /// <exception cref="ReceiptDataMissingException">A value required on the receipt is missing, such as the donor address.</exception>
    public async Task<(string? ReceiptNumber, byte[] Pdf)> RenderAsync(Guid receiptId, CancellationToken cancellationToken = default)
    {
        var document = await BuildAsync(receiptId, cancellationToken);
        try
        {
            return (document.ReceiptNumber, ReceiptPdfRenderer.Render(document));
        }
        catch (ReceiptTextNotPrintableException e)
        {
            throw new ReceiptDataMissingException(receiptId, [e.Message]);
        }
    }

    /// <summary>
    /// Returns everything printed on the receipt.
    /// </summary>
    /// <exception cref="ReceiptNotFoundException">The receipt does not exist.</exception>
    /// <exception cref="ReceiptDataMissingException">A value required on the receipt is missing, such as the donor address.</exception>
    public async Task<ReceiptDocument> BuildAsync(Guid receiptId, CancellationToken cancellationToken = default)
    {
        var receipt = await db.Receipts
            .AsNoTracking()
            .Include(r => r.Donor)
            .Include(r => r.ReplacesReceipt)
            .Include(r => r.Items).ThenInclude(i => i.FoodItem)
            .AsSplitQuery()
            .SingleOrDefaultAsync(r => r.Id == receiptId, cancellationToken)
            ?? throw new ReceiptNotFoundException(receiptId);

        var issued = receipt.ReceiptNumber is not null;
        var donor = issued
            ? new ReceiptDonor(receipt.DonorName, receipt.DonorAddress, receipt.DonorCity, receipt.DonorProvince, receipt.DonorPostalCode)
            : new ReceiptDonor(receipt.Donor.Name, receipt.Donor.Address, receipt.Donor.City, receipt.Donor.Province, receipt.Donor.PostalCode);

        var lines = receipt.Items
            .Where(i => issued || !i.ReceiptCancelled)
            .Select(i => new ReceiptDocumentLine(
                issued ? i.Description ?? string.Empty : i.FoodItem.Name,
                issued ? i.DonationDate : i.FoodItem.DonationDate,
                i.Quantity,
                i.Unit,
                i.UnitPrice,
                i.QualityPercent,
                DonationValue.CalculateLine(i.Quantity, i.UnitPrice, i.QualityPercent)))
            .OrderBy(l => l.DonationDate)
            .ThenBy(l => l.Description, StringComparer.CurrentCulture)
            .ToList();

        var problems = ReceiptIssueCheck.FindProblems(issuer.Value, donor, lines, receipt.TotalAmount, receipt.AdvantageAmount);
        if (problems.Count > 0)
        {
            throw new ReceiptDataMissingException(receiptId, problems);
        }

        var kind = (issued, receipt.Status) switch
        {
            (true, ReceiptStatus.Cancelled) => ReceiptDocumentKind.Cancelled,
            (true, _) => ReceiptDocumentKind.Official,
            _ => ReceiptDocumentKind.Preview,
        };

        return new ReceiptDocument(
            kind,
            issuer.Value,
            receipt.ReceiptNumber,
            receipt.IssuedAt is { } issuedAt ? ToMontrealDate(issuedAt) : null,
            donor,
            lines,
            receipt.TotalAmount,
            receipt.AdvantageAmount,
            receipt.ReplacesReceipt?.ReceiptNumber);
    }

    /// <summary>
    /// Day of a moment in Montreal time, which is the date printed on the receipt.
    /// </summary>
    public static DateOnly ToMontrealDate(DateTimeOffset moment) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Montreal).DateTime);

    /// <summary>
    /// Finds the Montreal time zone under its IANA name, or under its Windows name on a Windows server without ICU.
    /// </summary>
    private static TimeZoneInfo FindMontrealTimeZone()
    {
        foreach (var id in new[] { "America/Montreal", "America/Toronto", "Eastern Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                return zone;
            }
        }

        throw new TimeZoneNotFoundException("The Montreal time zone is not available on this server.");
    }
}
