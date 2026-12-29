using MoissonMontreal.Api.Receipts;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Receipts;

// The wording below is written again on purpose instead of reading ReceiptMentions, so a mention removed or changed by
// mistake in the code makes a test fail. The list must be validated with Moisson Montréal and the CRA documentation:
// see docs/receipts/tax-receipt-pdf.md.
public class ReceiptPdfRendererTests
{
    private const double LetterWidth = 612;
    private const double LetterHeight = 792;

    private static readonly DateOnly November3 = new(2026, 11, 3);
    private static readonly DateOnly November10 = new(2026, 11, 10);
    private static readonly DateOnly November30 = new(2026, 11, 30);

    public static TheoryData<string, string> MandatoryMentions => new()
    {
        { "official receipt statement (fr)", "Reçu officiel aux fins de l'impôt sur le revenu" },
        { "official receipt statement (en)", "Official receipt for income tax purposes" },
        { "organization name", TestReceiptIssuer.LegalName },
        { "organization address", TestReceiptIssuer.Address },
        { "organization city and postal code", $"{TestReceiptIssuer.City} ({TestReceiptIssuer.Province}) {TestReceiptIssuer.PostalCode}" },
        { "registration number label", "Numéro d'enregistrement de l'organisme de bienfaisance" },
        { "registration number", TestReceiptIssuer.RegistrationNumber },
        { "serial number label", "Reçu n°" },
        { "serial number", "DEN_000123" },
        { "place of issue label", "Lieu de délivrance" },
        { "place of issue", TestReceiptIssuer.PlaceOfIssue },
        { "donation date label", "Date de réception du don" },
        { "donation dates", "2026-11-03 au / to 2026-11-10" },
        { "issue date label", "Date de délivrance du reçu" },
        { "issue date", "2026-11-30" },
        { "donor label", "Nom et adresse du donateur" },
        { "donor name", "Boulangerie Saint-Éloi" },
        { "donor address", "4500, boulevard Saint-Laurent" },
        { "donor city and postal code", "Montréal (QC) H2T 1R2" },
        { "description label", "Description des biens reçus" },
        { "description of a line", "Pain de blé entier" },
        { "fair market value label", "Juste valeur marchande des biens reçus" },
        { "fair market value", "1 044,97 $" },
        { "advantage label", "Montant de l'avantage" },
        { "advantage", "0,00 $" },
        { "eligible amount label", "Montant admissible du don aux fins de l'impôt" },
        { "signature label", "Signature autorisée" },
        { "signatory", TestReceiptIssuer.SignatoryName },
        { "CRA name", "Agence du revenu du Canada" },
        { "CRA website", "canada.ca/charities-giving" },
    };

    [Theory]
    [MemberData(nameof(MandatoryMentions))]
    public void OfficialReceipt_ShowsEveryMandatoryMention(string mention, string expected)
    {
        var text = PdfText.Read(ReceiptPdfRenderer.Render(Official()));

        Assert.True(text.All.Contains(expected, StringComparison.Ordinal), $"The {mention} \"{expected}\" is missing from:\n{text.All}");
    }

    [Fact]
    public void Appraiser_IsShown_OnlyWhenThereIsOne()
    {
        var withoutAppraiser = PdfText.Read(ReceiptPdfRenderer.Render(Official()));
        var issuer = TestReceiptIssuer.Create();
        issuer.AppraiserName = "Évaluations Gagnon inc.";
        issuer.AppraiserAddress = "10, rue Sainte-Catherine, Montréal";
        var withAppraiser = PdfText.Read(ReceiptPdfRenderer.Render(Official() with { Issuer = issuer }));

        Assert.DoesNotContain("Évaluateur", withoutAppraiser.All);
        Assert.Contains("Évaluateur / Appraiser", withAppraiser.All);
        Assert.Contains("Évaluations Gagnon inc., 10, rue Sainte-Catherine, Montréal", withAppraiser.All);
    }

    [Fact]
    public void Advantage_IsSubtracted_FromTheEligibleAmount()
    {
        var text = PdfText.Read(ReceiptPdfRenderer.Render(Official() with { AdvantageAmount = 44.97m }));

        Assert.Contains("44,97 $", text.All);
        Assert.Contains("1 000,00 $", text.All);
    }

    [Fact]
    public void Pdf_IsOnLetterPaper_WithEmbeddedFonts()
    {
        var text = PdfText.Read(ReceiptPdfRenderer.Render(Official()));

        Assert.All(text.PageSizes, size => Assert.Equal((LetterWidth, LetterHeight), size));
        Assert.True(text.FontsEmbedded, "The fonts must be embedded so the receipt prints the same everywhere.");
    }

    [Fact]
    public void AccentsAndSpecialCharacters_AreKept()
    {
        var special = "Crème brûlée & œufs « bio » à 50 % (Ç, É, À, Ô, Ï, Ù, ë)";
        var receipt = Official() with { Lines = [Line(special, November3, 1m, 10m)], FairMarketValue = 10m };

        var text = PdfText.Read(ReceiptPdfRenderer.Render(receipt));

        Assert.Contains(special, text.All);
    }

    [Fact]
    public void ManyLines_ContinueOnMorePages_AllOnLetterPaper_WithTheTotalsAfterTheLastLine()
    {
        var lines = Enumerable.Range(1, 120)
            .Select(i => Line($"Article de test numéro {i:000}", November3, 1m, 1m))
            .ToList();
        var receipt = Official() with { Lines = lines, FairMarketValue = 120m };

        var text = PdfText.Read(ReceiptPdfRenderer.Render(receipt));

        Assert.True(text.Pages.Count > 1, "120 lines must not fit on one page.");
        Assert.All(text.PageSizes, size => Assert.Equal((LetterWidth, LetterHeight), size));
        Assert.All(Enumerable.Range(1, 120), i => Assert.Contains($"Article de test numéro {i:000}", text.All));
        Assert.All(text.Pages, page => Assert.Contains("DEN_000123", page));
        Assert.All(
            text.Pages.Where(page => page.Contains("Article de test", StringComparison.Ordinal)),
            page => Assert.Contains("Description Description", page));
        Assert.Contains($"Page {text.Pages.Count} / {text.Pages.Count}", text.Pages[^1]);
        Assert.True(
            text.All.IndexOf("Montant admissible du don", StringComparison.Ordinal) > text.All.IndexOf("Article de test numéro 120", StringComparison.Ordinal),
            "The totals must come after the last line.");
        Assert.Contains("120,00 $", text.All);
        Assert.Contains("Signature autorisée", text.Pages[^1]);
    }

    [Fact]
    public void LongNamesAndDescriptions_Wrap_WithoutLosingText()
    {
        var longName = string.Join(" ", Enumerable.Repeat("Coopérative alimentaire régionale", 7));
        var longWord = new string('é', 255);
        var longDescription = string.Join(" ", Enumerable.Repeat("Légumes variés", 18));
        var receipt = Official() with
        {
            Donor = Official().Donor with { Name = longName },
            Lines = [Line(longDescription, November3, 1m, 5m), Line(longWord, November3, 1m, 5m)],
            FairMarketValue = 10m,
        };

        var text = PdfText.Read(ReceiptPdfRenderer.Render(receipt));

        var compact = text.All.Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains(longName.Replace(" ", string.Empty, StringComparison.Ordinal), compact);
        Assert.Contains(longDescription.Replace(" ", string.Empty, StringComparison.Ordinal), compact);
        Assert.Contains(longWord, compact);
    }

    [Fact]
    public void ReplacementReceipt_StatesWhichReceiptItReplaces()
    {
        var text = PdfText.Read(ReceiptPdfRenderer.Render(Official() with { ReplacedReceiptNumber = "DEN_000045" }));

        Assert.Contains("Ce reçu annule et remplace le reçu n° DEN_000045", text.All);
        Assert.Contains("This receipt cancels and replaces receipt No. DEN_000045", text.All);
    }

    [Fact]
    public void Signature_IsPrintedOnlyWhenThereIsOne()
    {
        Assert.Equal(0, PdfText.Read(ReceiptPdfRenderer.Render(Official())).ImageCount);
        Assert.Equal(1, PdfText.Read(ReceiptPdfRenderer.Render(Official() with { Signature = TestReceiptIssuer.Signature })).ImageCount);
    }

    [Fact]
    public void CancelledReceipt_SaysItIsNotValid()
    {
        var text = PdfText.Read(ReceiptPdfRenderer.Render(Official() with { Kind = ReceiptDocumentKind.Cancelled }));

        Assert.Contains("REÇU ANNULÉ", text.All);
        Assert.Contains("not valid for income tax purposes", text.All);
    }

    [Fact]
    public void Preview_HasNoNumber_AndSaysItIsNotAReceipt()
    {
        var preview = Official() with { Kind = ReceiptDocumentKind.Preview, ReceiptNumber = null, IssueDate = null };

        var text = PdfText.Read(ReceiptPdfRenderer.Render(preview));

        Assert.Contains("APERÇU : ce document n'est pas un reçu officiel", text.All);
        Assert.Contains("à attribuer / to be assigned", text.All);
        Assert.DoesNotContain("DEN_", text.All);
    }

    [Theory]
    [InlineData("Pain 🍞")]
    [InlineData("寿司")]
    public void TextTheFontCannotPrint_IsRefused_NotDroppedSilently(string description)
    {
        var receipt = Official() with { Lines = [Line(description, November3, 1m, 10m)], FairMarketValue = 10m };

        var e = Assert.Throws<ReceiptTextNotPrintableException>(() => ReceiptPdfRenderer.Render(receipt));

        Assert.Equal(description, e.Text);
        Assert.Contains($"The text \"{description}\" has characters the receipt cannot print", e.Message);
    }

    [Fact]
    public void TypographicCharactersAndLineBreaks_AreKept()
    {
        var receipt = Official() with
        {
            Lines = [Line("Œufs € ½ – « bio » “frais” ’ …", November3, 1m, 10m), Line("Ligne\tavec\nsaut", November3, 1m, 10m)],
            FairMarketValue = 20m,
        };

        var text = PdfText.Read(ReceiptPdfRenderer.Render(receipt));

        Assert.Contains("Œufs € ½ – « bio » “frais” ’ …", text.All);
        Assert.Contains("Ligne avec saut", text.All);
    }

    [Fact]
    public void ZeroValueReceipt_IsPrinted_WithZeroAmounts()
    {
        var receipt = Official() with { Lines = [Line("Pain de grade C", November3, 10m, 4m, 0m)], FairMarketValue = 0m };

        var text = PdfText.Read(ReceiptPdfRenderer.Render(receipt));

        Assert.Contains("Pain de grade C", text.All);
        Assert.Contains("0 %", text.All);
    }

    [Fact]
    public void SingleDonationDay_IsPrintedOnce()
    {
        var receipt = Official() with { Lines = [Line("Pain", November3, 1m, 10m), Line("Lait", November3, 1m, 10m)], FairMarketValue = 20m };

        var text = PdfText.Read(ReceiptPdfRenderer.Render(receipt));

        Assert.Contains("Date the gift was received : 2026-11-03", text.All);
        Assert.DoesNotContain("au / to", text.All);
    }

    [Theory]
    [InlineData("2026-12-31T04:59:59Z", "2026-12-30")]
    [InlineData("2026-12-31T05:00:00Z", "2026-12-31")]
    [InlineData("2027-01-01T03:00:00Z", "2026-12-31")]
    [InlineData("2026-07-01T03:59:59Z", "2026-06-30")]
    public void IssueDate_IsTheDayInMontreal_NotInUtc(string utc, string expected)
    {
        Assert.Equal(DateOnly.Parse(expected), ReceiptDocumentService.ToMontrealDate(DateTimeOffset.Parse(utc)));
    }

    [Theory]
    [InlineData(0, "0,00 $")]
    [InlineData(0.23, "0,23 $")]
    [InlineData(1234.5, "1 234,50 $")]
    [InlineData(1234567.89, "1 234 567,89 $")]
    public void FormatMoney_UsesTheQuebecFormat(decimal amount, string expected)
    {
        Assert.Equal(expected, PdfText.Normalize(ReceiptPdfRenderer.FormatMoney(amount)));
    }

    private static ReceiptDocument Official() => new(
        ReceiptDocumentKind.Official,
        TestReceiptIssuer.Create(),
        "DEN_000123",
        November30,
        new ReceiptDonor("Boulangerie Saint-Éloi", "4500, boulevard Saint-Laurent", "Montréal", "QC", "H2T 1R2"),
        [
            Line("Pain de blé entier", November3, 12.50m, 4.00m, 75m),
            Line("Pommes Cortland (caisse)", November10, 3m, 2.49m, 100m),
            Line("Fromage cheddar québécois", November10, 100m, 10.00m, 100m),
        ],
        1044.97m,
        0m,
        null);

    private static ReceiptDocumentLine Line(string description, DateOnly date, decimal quantity, decimal unitPrice, decimal percent = 100m) =>
        new(description, date, quantity, "kg", unitPrice, percent, Math.Round(quantity * unitPrice * percent / 100m, 2, MidpointRounding.AwayFromZero));
}
