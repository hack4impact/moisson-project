namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// The organization that issues the tax receipts, as registered with the Canada Revenue Agency (CRA).
/// Read from the <c>ReceiptIssuer</c> section of the API settings. Every required value must be filled before a receipt can be
/// issued: a receipt without them may be refused by the CRA.
/// </summary>
public class ReceiptIssuer
{
    /// <summary>
    /// Name of the settings section.
    /// </summary>
    public const string SectionName = "ReceiptIssuer";

    /// <summary>
    /// Default address of the CRA charities page printed on every receipt, in French and in English.
    /// </summary>
    public const string DefaultCraWebsite = "canada.ca/organismes-bienfaisance-dons | canada.ca/charities-giving";

    /// <summary>
    /// Name of the organization exactly as on file with the CRA.
    /// </summary>
    public string LegalName { get; set; } = string.Empty;

    /// <summary>
    /// Street address of the organization as on file with the CRA.
    /// </summary>
    public string Address { get; set; } = string.Empty;

    /// <summary>
    /// City of the organization as on file with the CRA.
    /// </summary>
    public string City { get; set; } = string.Empty;

    /// <summary>
    /// Province of the organization as on file with the CRA.
    /// </summary>
    public string Province { get; set; } = string.Empty;

    /// <summary>
    /// Postal code of the organization as on file with the CRA.
    /// </summary>
    public string PostalCode { get; set; } = string.Empty;

    /// <summary>
    /// Charity registration number given by the CRA, such as 123456789 RR 0001.
    /// </summary>
    public string RegistrationNumber { get; set; } = string.Empty;

    /// <summary>
    /// Place where the receipts are issued, such as Montréal (Québec).
    /// </summary>
    public string PlaceOfIssue { get; set; } = string.Empty;

    /// <summary>
    /// Name of the person authorized to sign the receipts.
    /// </summary>
    public string SignatoryName { get; set; } = string.Empty;

    /// <summary>
    /// Title of the person authorized to sign the receipts, such as Director of Finance. Optional.
    /// </summary>
    public string? SignatoryTitle { get; set; }

    /// <summary>
    /// Name of the appraiser who set the value of the donated food, printed only when it is set. Optional.
    /// </summary>
    public string? AppraiserName { get; set; }

    /// <summary>
    /// Address of the appraiser, printed with their name. Required when <see cref="AppraiserName"/> is set.
    /// </summary>
    public string? AppraiserAddress { get; set; }

    /// <summary>
    /// Address of the CRA web page printed on every receipt.
    /// </summary>
    public string CraWebsite { get; set; } = DefaultCraWebsite;

    /// <summary>
    /// Returns one message for each required value that is empty, naming the setting to fill.
    /// </summary>
    public IReadOnlyList<string> FindMissingSettings()
    {
        var missing = new List<string>();
        Require(LegalName, nameof(LegalName), "name of the organization");
        Require(Address, nameof(Address), "address of the organization");
        Require(City, nameof(City), "city of the organization");
        Require(Province, nameof(Province), "province of the organization");
        Require(PostalCode, nameof(PostalCode), "postal code of the organization");
        Require(RegistrationNumber, nameof(RegistrationNumber), "charity registration number");
        Require(PlaceOfIssue, nameof(PlaceOfIssue), "place of issue");
        Require(SignatoryName, nameof(SignatoryName), "name of the authorized signatory");
        Require(CraWebsite, nameof(CraWebsite), "address of the CRA website");
        if (!string.IsNullOrWhiteSpace(AppraiserName))
        {
            Require(AppraiserAddress, nameof(AppraiserAddress), "address of the appraiser");
        }

        return missing;

        void Require(string? value, string key, string label)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                missing.Add($"The {label} is not configured. Set {SectionName}:{key} in the API settings.");
            }
        }
    }
}
