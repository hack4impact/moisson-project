namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// Everything printed on a tax receipt, ready to be drawn as a PDF. For an issued receipt, every value comes from what was
/// frozen on the receipt when it was issued, so a later change to the donor or the food items does not change the document.
/// </summary>
/// <param name="Kind">Whether the document is a valid receipt, a cancelled one or a preview.</param>
/// <param name="Issuer">Organization that issues the receipt.</param>
/// <param name="ReceiptNumber">Serial number of the receipt, or null for a preview.</param>
/// <param name="IssueDate">Day the receipt was issued in Montreal time, or null for a preview.</param>
/// <param name="Donor">Name and address of the donor.</param>
/// <param name="Lines">Food items given, one per line, in the order they are printed.</param>
/// <param name="FairMarketValue">Fair market value of the gift: the sum of the line values, in dollars.</param>
/// <param name="AdvantageAmount">Value of the advantage the donor received, in dollars. Zero if none.</param>
/// <param name="ReplacedReceiptNumber">Number of the cancelled receipt this one replaces, or null.</param>
/// <param name="Signature">PNG image of the signature, or null for a preview.</param>
public sealed record ReceiptDocument(
    ReceiptDocumentKind Kind,
    ReceiptIssuer Issuer,
    string? ReceiptNumber,
    DateOnly? IssueDate,
    ReceiptDonor Donor,
    IReadOnlyList<ReceiptDocumentLine> Lines,
    decimal FairMarketValue,
    decimal AdvantageAmount,
    string? ReplacedReceiptNumber,
    byte[]? Signature = null)
{
    /// <summary>
    /// Amount the donor can claim: the fair market value minus the advantage.
    /// </summary>
    public decimal EligibleAmount => FairMarketValue - AdvantageAmount;

    /// <summary>
    /// First day a food item of the receipt was received.
    /// </summary>
    public DateOnly? FirstDonationDate => Lines.Where(l => l.DonationDate is not null).Min(l => l.DonationDate);

    /// <summary>
    /// Last day a food item of the receipt was received.
    /// </summary>
    public DateOnly? LastDonationDate => Lines.Where(l => l.DonationDate is not null).Max(l => l.DonationDate);
}

/// <summary>
/// Whether a receipt document can be given to the donor.
/// </summary>
public enum ReceiptDocumentKind
{
    /// <summary>
    /// An issued receipt, valid for income tax purposes.
    /// </summary>
    Official,

    /// <summary>
    /// A receipt that was issued, then cancelled. It is printed with a cancelled banner, for the records only.
    /// </summary>
    Cancelled,

    /// <summary>
    /// A receipt not issued yet, printed with a preview banner and no number, so it can be checked before it is issued.
    /// </summary>
    Preview,
}

/// <summary>
/// Name and address of a donor as printed on a receipt.
/// </summary>
public sealed record ReceiptDonor(string? Name, string? Address, string? City, string? Province, string? PostalCode)
{
    /// <summary>
    /// Returns the name of each part of the name and address that is empty, such as "postal code".
    /// </summary>
    public IReadOnlyList<string> MissingParts()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(Name)) missing.Add("name");
        if (string.IsNullOrWhiteSpace(Address)) missing.Add("street address");
        if (string.IsNullOrWhiteSpace(City)) missing.Add("city");
        if (string.IsNullOrWhiteSpace(Province)) missing.Add("province");
        if (string.IsNullOrWhiteSpace(PostalCode)) missing.Add("postal code");
        return missing;
    }
}

/// <summary>
/// One food item printed on a receipt.
/// </summary>
/// <param name="Description">Description of the food.</param>
/// <param name="DonationDate">Day the food was received.</param>
/// <param name="Quantity">Quantity given.</param>
/// <param name="Unit">Unit of the quantity, such as kg.</param>
/// <param name="UnitPrice">Price of one unit used for the value, in dollars.</param>
/// <param name="QualityPercent">Share of the price kept for the quality of the food, from 0 to 100.</param>
/// <param name="Value">Fair market value of the line, rounded to the cent.</param>
public sealed record ReceiptDocumentLine(
    string Description,
    DateOnly? DonationDate,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    decimal QualityPercent,
    decimal Value);
