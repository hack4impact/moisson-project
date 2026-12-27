using System.Globalization;
using MoissonMontreal.Core.Pricing;

namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// Lists what prevents a receipt from being a valid tax receipt: a setting of the organization not filled, an incomplete donor
/// name or address, no food item, or a total that does not match its lines. A receipt is issued only when the list is empty.
/// </summary>
public static class ReceiptIssueCheck
{
    /// <summary>
    /// Returns one message per problem, or an empty list when the receipt can be issued.
    /// </summary>
    /// <param name="issuer">Organization that issues the receipt.</param>
    /// <param name="donor">Name and address of the donor that would be printed.</param>
    /// <param name="lines">Food items of the receipt.</param>
    /// <param name="totalAmount">Total stored on the receipt.</param>
    /// <param name="advantageAmount">Advantage stored on the receipt.</param>
    public static IReadOnlyList<string> FindProblems(
        ReceiptIssuer issuer,
        ReceiptDonor donor,
        IReadOnlyCollection<ReceiptDocumentLine> lines,
        decimal totalAmount,
        decimal advantageAmount)
    {
        var problems = new List<string>(issuer.FindMissingSettings());

        var missingDonorParts = donor.MissingParts();
        if (missingDonorParts.Count > 0)
        {
            problems.Add(
                $"The donor profile is incomplete: the {Join(missingDonorParts)} {(missingDonorParts.Count == 1 ? "is" : "are")} missing. " +
                "Complete the donor profile before issuing the receipt.");
        }

        if (lines.Count == 0)
        {
            problems.Add("The receipt has no food item. Add the donated food before issuing the receipt.");
        }
        else
        {
            if (lines.Any(l => string.IsNullOrWhiteSpace(l.Description)))
            {
                problems.Add("A food item of the receipt has no description.");
            }

            if (lines.Any(l => l.DonationDate is null))
            {
                problems.Add("A food item of the receipt has no donation date.");
            }

            var sum = lines.Sum(l => DonationValue.CalculateLine(l.Quantity, l.UnitPrice, l.QualityPercent));
            if (sum != totalAmount)
            {
                problems.Add(
                    $"The total of the receipt ({Format(totalAmount)}) does not match the sum of its food items ({Format(sum)}). " +
                    "Recalculate the receipt before issuing it.");
            }
        }

        if (advantageAmount < 0 || advantageAmount > totalAmount)
        {
            problems.Add($"The advantage ({Format(advantageAmount)}) must be between $0.00 and the total of the receipt.");
        }

        return problems;
    }

    private static string Join(IReadOnlyList<string> parts) =>
        parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";

    private static string Format(decimal amount) => amount.ToString("$0.00", CultureInfo.InvariantCulture);
}
