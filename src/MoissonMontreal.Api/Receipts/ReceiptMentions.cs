namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Wording printed on every tax receipt. The list of mentions comes from general knowledge of the Canada Revenue Agency (CRA)
/// requirements for a receipt of a gift of property, not from an official source: it must be validated with Moisson Montréal
/// and against the CRA documentation, with the Quebec requirements, before receipts are issued for real.
/// See docs/receipts/tax-receipt-pdf.md. The tests check each mention in the text of the PDF with their own copy of the wording.
/// </summary>
public static class ReceiptMentions
{
    public const string TitleFr = "Reçu officiel aux fins de l'impôt sur le revenu";
    public const string TitleEn = "Official receipt for income tax purposes";

    public const string RegistrationNumberFr = "Numéro d'enregistrement de l'organisme de bienfaisance";
    public const string RegistrationNumberEn = "Charity registration number";

    public const string SerialNumberFr = "Reçu n°";
    public const string SerialNumberEn = "Receipt No.";

    public const string DonationDateFr = "Date de réception du don";
    public const string DonationDateEn = "Date the gift was received";

    public const string IssueDateFr = "Date de délivrance du reçu";
    public const string IssueDateEn = "Date the receipt was issued";

    public const string PlaceOfIssueFr = "Lieu de délivrance";
    public const string PlaceOfIssueEn = "Place of issue";

    public const string DonorFr = "Nom et adresse du donateur";
    public const string DonorEn = "Donor's name and address";

    public const string DescriptionFr = "Description des biens reçus (don en nature)";
    public const string DescriptionEn = "Description of the property received (gift in kind)";

    public const string LineValueFr = "Juste valeur marchande";
    public const string LineValueEn = "Fair market value";

    public const string FairMarketValueFr = "Juste valeur marchande des biens reçus";
    public const string FairMarketValueEn = "Fair market value of the property received";

    public const string AdvantageFr = "Montant de l'avantage";
    public const string AdvantageEn = "Amount of the advantage";

    public const string EligibleAmountFr = "Montant admissible du don aux fins de l'impôt";
    public const string EligibleAmountEn = "Eligible amount of the gift for tax purposes";

    public const string AppraiserFr = "Évaluateur";
    public const string AppraiserEn = "Appraiser";

    public const string SignatureFr = "Signature autorisée";
    public const string SignatureEn = "Authorized signature";

    public const string CraFr = "Agence du revenu du Canada";
    public const string CraEn = "Canada Revenue Agency";

    public const string ReplacesFr = "Ce reçu annule et remplace le reçu n°";
    public const string ReplacesEn = "This receipt cancels and replaces receipt No.";

    public const string CancelledFr = "REÇU ANNULÉ : ce reçu n'est plus valide aux fins de l'impôt";
    public const string CancelledEn = "CANCELLED RECEIPT: not valid for income tax purposes";
    public const string CancelledWatermark = "ANNULÉ / CANCELLED";

    public const string PreviewFr = "APERÇU : ce document n'est pas un reçu officiel";
    public const string PreviewEn = "PREVIEW: this document is not an official receipt";
    public const string PreviewWatermark = "APERÇU / PREVIEW";

    public const string NumberToBeAssigned = "à attribuer / to be assigned";
}
