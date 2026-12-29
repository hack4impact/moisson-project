namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Wording printed on every tax receipt. The list of mentions comes from general knowledge of the Canada Revenue Agency (CRA)
/// requirements for a receipt of a gift of property, not from an official source: it must be validated with Moisson Montréal
/// and against the CRA documentation, with the Quebec requirements, before receipts are issued for real.
/// See docs/receipts/tax-receipt-pdf.md. The tests check each mention in the text of the PDF with their own copy of the wording.
/// </summary>
public static class ReceiptMentions
{
    /// <summary>
    /// Title of the receipt, in French.
    /// </summary>
    public const string TitleFr = "Reçu officiel aux fins de l'impôt sur le revenu";
    /// <summary>
    /// Title of the receipt, in English.
    /// </summary>
    public const string TitleEn = "Official receipt for income tax purposes";

    /// <summary>
    /// Label of the charity registration number, in French.
    /// </summary>
    public const string RegistrationNumberFr = "Numéro d'enregistrement de l'organisme de bienfaisance";
    /// <summary>
    /// Label of the charity registration number, in English.
    /// </summary>
    public const string RegistrationNumberEn = "Charity registration number";

    /// <summary>
    /// Label of the receipt number, in French.
    /// </summary>
    public const string SerialNumberFr = "Reçu n°";
    /// <summary>
    /// Label of the receipt number, in English.
    /// </summary>
    public const string SerialNumberEn = "Receipt No.";

    /// <summary>
    /// Label of the date of the gift, in French.
    /// </summary>
    public const string DonationDateFr = "Date de réception du don";
    /// <summary>
    /// Label of the date of the gift, in English.
    /// </summary>
    public const string DonationDateEn = "Date the gift was received";

    /// <summary>
    /// Label of the date of issue, in French.
    /// </summary>
    public const string IssueDateFr = "Date de délivrance du reçu";
    /// <summary>
    /// Label of the date of issue, in English.
    /// </summary>
    public const string IssueDateEn = "Date the receipt was issued";

    /// <summary>
    /// Label of the place of issue, in French.
    /// </summary>
    public const string PlaceOfIssueFr = "Lieu de délivrance";
    /// <summary>
    /// Label of the place of issue, in English.
    /// </summary>
    public const string PlaceOfIssueEn = "Place of issue";

    /// <summary>
    /// Label of the name and address of the donor, in French.
    /// </summary>
    public const string DonorFr = "Nom et adresse du donateur";
    /// <summary>
    /// Label of the name and address of the donor, in English.
    /// </summary>
    public const string DonorEn = "Donor's name and address";

    /// <summary>
    /// Title of the list of food items, in French.
    /// </summary>
    public const string DescriptionFr = "Description des biens reçus (don en nature)";
    /// <summary>
    /// Title of the list of food items, in English.
    /// </summary>
    public const string DescriptionEn = "Description of the property received (gift in kind)";

    /// <summary>
    /// Header of the value of each food item, in French.
    /// </summary>
    public const string LineValueFr = "Juste valeur marchande";
    /// <summary>
    /// Header of the value of each food item, in English.
    /// </summary>
    public const string LineValueEn = "Fair market value";

    /// <summary>
    /// Label of the total fair market value, in French.
    /// </summary>
    public const string FairMarketValueFr = "Juste valeur marchande des biens reçus";
    /// <summary>
    /// Label of the total fair market value, in English.
    /// </summary>
    public const string FairMarketValueEn = "Fair market value of the property received";

    /// <summary>
    /// Label of the advantage received by the donor, in French.
    /// </summary>
    public const string AdvantageFr = "Montant de l'avantage";
    /// <summary>
    /// Label of the advantage received by the donor, in English.
    /// </summary>
    public const string AdvantageEn = "Amount of the advantage";

    /// <summary>
    /// Label of the eligible amount, in French.
    /// </summary>
    public const string EligibleAmountFr = "Montant admissible du don aux fins de l'impôt";
    /// <summary>
    /// Label of the eligible amount, in English.
    /// </summary>
    public const string EligibleAmountEn = "Eligible amount of the gift for tax purposes";

    /// <summary>
    /// Label of the appraiser, in French.
    /// </summary>
    public const string AppraiserFr = "Évaluateur";
    /// <summary>
    /// Label of the appraiser, in English.
    /// </summary>
    public const string AppraiserEn = "Appraiser";

    /// <summary>
    /// Label of the signature, in French.
    /// </summary>
    public const string SignatureFr = "Signature autorisée";
    /// <summary>
    /// Label of the signature, in English.
    /// </summary>
    public const string SignatureEn = "Authorized signature";

    /// <summary>
    /// Name of the Canada Revenue Agency, in French.
    /// </summary>
    public const string CraFr = "Agence du revenu du Canada";
    /// <summary>
    /// Name of the Canada Revenue Agency, in English.
    /// </summary>
    public const string CraEn = "Canada Revenue Agency";

    /// <summary>
    /// Text before the number of the receipt that is replaced, in French.
    /// </summary>
    public const string ReplacesFr = "Ce reçu annule et remplace le reçu n°";
    /// <summary>
    /// Text before the number of the receipt that is replaced, in English.
    /// </summary>
    public const string ReplacesEn = "This receipt cancels and replaces receipt No.";

    /// <summary>
    /// Notice on a cancelled receipt, in French.
    /// </summary>
    public const string CancelledFr = "REÇU ANNULÉ : ce reçu n'est plus valide aux fins de l'impôt";
    /// <summary>
    /// Notice on a cancelled receipt, in English.
    /// </summary>
    public const string CancelledEn = "CANCELLED RECEIPT: not valid for income tax purposes";
    /// <summary>
    /// Text across the page of a cancelled receipt.
    /// </summary>
    public const string CancelledWatermark = "ANNULÉ / CANCELLED";

    /// <summary>
    /// Notice on a preview, in French.
    /// </summary>
    public const string PreviewFr = "APERÇU : ce document n'est pas un reçu officiel";
    /// <summary>
    /// Notice on a preview, in English.
    /// </summary>
    public const string PreviewEn = "PREVIEW: this document is not an official receipt";
    /// <summary>
    /// Text across the page of a preview.
    /// </summary>
    public const string PreviewWatermark = "APERÇU / PREVIEW";

    /// <summary>
    /// Shown in place of the number and the date of issue until the receipt is issued.
    /// </summary>
    public const string NumberToBeAssigned = "à attribuer / to be assigned";
}
