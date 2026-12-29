using System.Globalization;
using System.Text.RegularExpressions;
using MoissonMontreal.Core.Receipts;
using QuestPDF.Drawing.Exceptions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Draws a tax receipt as a PDF on letter paper, in French with the English translation of each mention.
/// The layout follows the receipt template of Moisson Montréal as far as it is known; it must be compared with the template
/// provided by the client before it is used for real receipts. The font is Lato, embedded in the PDF, so accents print the
/// same on every computer. Long names and descriptions wrap, and the table of food items continues on the next pages,
/// with its header repeated.
/// </summary>
public static partial class ReceiptPdfRenderer
{
    private const string Font = "Lato";
    private const float BaseFontSize = 9;
    private const string Primary = "#1F4E79";
    private const string Muted = "#5A5A5A";
    private const string Rule = "#BFBFBF";

    private static readonly NumberFormatInfo FrenchNumbers = CreateFrenchNumbers();

    static ReceiptPdfRenderer()
    {
        // Moisson Montréal is a registered charity, which the QuestPDF Community license covers.
        QuestPDF.Settings.License = LicenseType.Community;
        // Use only the fonts shipped with QuestPDF, so the PDF is the same on every server.
        QuestPDF.Settings.UseSystemFonts = false;
    }

    /// <summary>
    /// Returns the PDF of a receipt.
    /// </summary>
    /// <exception cref="ReceiptTextNotPrintableException">
    /// A text of the receipt has characters the font cannot print, such as an emoji. They are never dropped silently,
    /// because the receipt must show the donor's name exactly.
    /// </exception>
    public static byte[] Render(ReceiptDocument receipt)
    {
        try
        {
            return Document.Create(container => container.Page(page => ComposePage(page, receipt)))
                .WithMetadata(new DocumentMetadata
                {
                    Title = receipt.ReceiptNumber is null
                        ? $"{ReceiptMentions.TitleFr} ({ReceiptMentions.PreviewFr})"
                        : $"{ReceiptMentions.TitleFr} {receipt.ReceiptNumber}",
                    Author = receipt.Issuer.LegalName,
                    Subject = ReceiptMentions.TitleEn,
                    Language = "fr-CA",
                })
                .GeneratePdf();
        }
        catch (DocumentDrawingException e) when (e.Message.Contains("glyph", StringComparison.OrdinalIgnoreCase))
        {
            throw new ReceiptTextNotPrintableException(QuotedText().Match(e.Message) is { Success: true } match ? match.Groups[1].Value : null, e);
        }
    }

    /// <summary>
    /// Formats an amount the way it is printed on the receipt, such as 1 234,56 $.
    /// </summary>
    public static string FormatMoney(decimal amount) => amount.ToString("#,##0.00", FrenchNumbers) + " $";

    /// <summary>
    /// Formats a unit price, with up to 4 decimals, such as 0,125 $.
    /// </summary>
    public static string FormatUnitPrice(decimal amount) => amount.ToString("#,##0.00##", FrenchNumbers) + " $";

    /// <summary>
    /// Formats a date the way it is printed on the receipt: 2026-11-30.
    /// </summary>
    public static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static void ComposePage(PageDescriptor page, ReceiptDocument receipt)
    {
        page.Size(PageSizes.Letter);
        page.Margin(0.6f, Unit.Inch);
        page.PageColor(Colors.White);
        page.DefaultTextStyle(x => x.FontFamily(Font).FontSize(BaseFontSize).LineHeight(1.2f));

        page.Header().Element(c => ComposeHeader(c, receipt));
        page.Content().PaddingVertical(10).Element(c => ComposeContent(c, receipt));
        page.Footer().Element(c => ComposeFooter(c, receipt));

        if (receipt.Kind != ReceiptDocumentKind.Official)
        {
            page.Foreground()
                .AlignCenter()
                .AlignMiddle()
                .Rotate(-30)
                .Text(receipt.Kind == ReceiptDocumentKind.Cancelled ? ReceiptMentions.CancelledWatermark : ReceiptMentions.PreviewWatermark)
                .FontSize(64)
                .Bold()
                .FontColor("#33C00000");
        }
    }

    private static void ComposeHeader(IContainer container, ReceiptDocument receipt)
    {
        var issuer = receipt.Issuer;
        container.Column(column =>
        {
            column.Item().Row(row =>
            {
                row.RelativeItem(3).Column(org =>
                {
                    org.Item().Text(issuer.LegalName).FontSize(14).Bold().FontColor(Primary);
                    org.Item().Text(issuer.Address);
                    org.Item().Text($"{issuer.City} ({issuer.Province}) {issuer.PostalCode}");
                    org.Item().PaddingTop(2).Text(text =>
                    {
                        text.Span($"{ReceiptMentions.RegistrationNumberFr} / {ReceiptMentions.RegistrationNumberEn} : ").FontColor(Muted);
                        text.Span(issuer.RegistrationNumber).Bold();
                    });
                });

                row.RelativeItem(2).AlignRight().Column(title =>
                {
                    title.Item().AlignRight().Text(ReceiptMentions.TitleFr).FontSize(11).Bold().FontColor(Primary);
                    title.Item().AlignRight().Text(ReceiptMentions.TitleEn).Italic().FontColor(Muted);
                    title.Item().PaddingTop(4).AlignRight().Text(text =>
                    {
                        text.Span($"{ReceiptMentions.SerialNumberFr} / {ReceiptMentions.SerialNumberEn} : ").FontColor(Muted);
                        text.Span(receipt.ReceiptNumber ?? ReceiptMentions.NumberToBeAssigned).Bold().FontSize(11);
                    });
                });
            });

            column.Item().PaddingTop(6).LineHorizontal(1).LineColor(Primary);
        });
    }

    private static void ComposeContent(IContainer container, ReceiptDocument receipt)
    {
        container.Column(column =>
        {
            column.Spacing(10);

            if (receipt.Kind == ReceiptDocumentKind.Preview)
            {
                column.Item().Background("#FDECEA").Padding(6)
                    .Text($"{ReceiptMentions.PreviewFr} / {ReceiptMentions.PreviewEn}").Bold().FontColor("#C00000");
            }
            else if (receipt.Kind == ReceiptDocumentKind.Cancelled)
            {
                column.Item().Background("#FDECEA").Padding(6)
                    .Text($"{ReceiptMentions.CancelledFr} / {ReceiptMentions.CancelledEn}").Bold().FontColor("#C00000");
            }

            if (receipt.ReplacedReceiptNumber is not null)
            {
                column.Item().Border(1).BorderColor(Primary).Padding(6).Text(text =>
                {
                    text.Span($"{ReceiptMentions.ReplacesFr} {receipt.ReplacedReceiptNumber}").Bold();
                    text.Span($" / {ReceiptMentions.ReplacesEn} {receipt.ReplacedReceiptNumber}").Italic();
                });
            }

            column.Item().Row(row =>
            {
                row.Spacing(16);
                row.RelativeItem().Element(c => ComposeDonor(c, receipt.Donor));
                row.RelativeItem().Element(c => ComposeDates(c, receipt));
            });

            column.Item().Element(c => ComposeLines(c, receipt));
            column.Item().Element(c => ComposeTotals(c, receipt));

            if (!string.IsNullOrWhiteSpace(receipt.Issuer.AppraiserName))
            {
                column.Item().Text(text =>
                {
                    text.Span($"{ReceiptMentions.AppraiserFr} / {ReceiptMentions.AppraiserEn} : ").FontColor(Muted);
                    text.Span($"{receipt.Issuer.AppraiserName}, {receipt.Issuer.AppraiserAddress}");
                });
            }

            column.Item().ShowEntire().Element(c => ComposeSignature(c, receipt));
        });
    }

    private static void ComposeDonor(IContainer container, ReceiptDonor donor)
    {
        container.Border(1).BorderColor(Rule).Padding(8).Column(column =>
        {
            column.Item().Text($"{ReceiptMentions.DonorFr} / {ReceiptMentions.DonorEn}").FontColor(Muted);
            column.Item().PaddingTop(2).Text(donor.Name ?? string.Empty).FontSize(11).Bold();
            column.Item().Text(donor.Address ?? string.Empty);
            column.Item().Text($"{donor.City} ({donor.Province}) {donor.PostalCode}");
        });
    }

    private static void ComposeDates(IContainer container, ReceiptDocument receipt)
    {
        container.Border(1).BorderColor(Rule).Padding(8).Column(column =>
        {
            column.Spacing(3);
            Field(column, ReceiptMentions.DonationDateFr, ReceiptMentions.DonationDateEn, DonationDates(receipt));
            Field(
                column,
                ReceiptMentions.IssueDateFr,
                ReceiptMentions.IssueDateEn,
                receipt.IssueDate is { } issued ? FormatDate(issued) : ReceiptMentions.NumberToBeAssigned);
            Field(column, ReceiptMentions.PlaceOfIssueFr, ReceiptMentions.PlaceOfIssueEn, receipt.Issuer.PlaceOfIssue);
        });

        static void Field(ColumnDescriptor column, string french, string english, string value) =>
            column.Item().Text(text =>
            {
                text.Span($"{french} / {english} : ").FontColor(Muted);
                text.Span(value).Bold();
            });
    }

    private static string DonationDates(ReceiptDocument receipt) =>
        (receipt.FirstDonationDate, receipt.LastDonationDate) switch
        {
            ({ } first, { } last) when first == last => FormatDate(first),
            ({ } first, { } last) => $"{FormatDate(first)} au / to {FormatDate(last)}",
            _ => string.Empty,
        };

    private static void ComposeLines(IContainer container, ReceiptDocument receipt)
    {
        container.Column(column =>
        {
            column.Item().PaddingBottom(4)
                .Text($"{ReceiptMentions.DescriptionFr} / {ReceiptMentions.DescriptionEn}")
                .Bold()
                .FontColor(Primary);

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(62);
                    columns.RelativeColumn(4);
                    columns.ConstantColumn(62);
                    columns.ConstantColumn(62);
                    columns.ConstantColumn(44);
                    columns.ConstantColumn(72);
                });

                table.Header(header =>
                {
                    HeaderCell(header.Cell(), "Date", "Date");
                    HeaderCell(header.Cell(), "Description", "Description");
                    HeaderCell(header.Cell(), "Quantité", "Quantity", right: true);
                    HeaderCell(header.Cell(), "Prix unitaire", "Unit price", right: true);
                    HeaderCell(header.Cell(), "Qualité", "Quality", right: true);
                    HeaderCell(header.Cell(), ReceiptMentions.LineValueFr, ReceiptMentions.LineValueEn, right: true);
                });

                foreach (var line in receipt.Lines)
                {
                    BodyCell(table.Cell()).Text(line.DonationDate is { } date ? FormatDate(date) : string.Empty);
                    BodyCell(table.Cell()).Text(line.Description);
                    BodyCell(table.Cell()).AlignRight().Text($"{line.Quantity.ToString("#,##0.##", FrenchNumbers)} {line.Unit}");
                    BodyCell(table.Cell()).AlignRight().Text(FormatUnitPrice(line.UnitPrice));
                    BodyCell(table.Cell()).AlignRight().Text($"{line.QualityPercent.ToString("0.##", FrenchNumbers)} %");
                    BodyCell(table.Cell()).AlignRight().Text(FormatMoney(line.Value));
                }
            });
        });

        static void HeaderCell(IContainer cell, string french, string english, bool right = false)
        {
            var box = cell.Background("#EAF1F8").BorderBottom(1).BorderColor(Primary).PaddingVertical(3).PaddingHorizontal(4);
            if (right)
            {
                box = box.AlignRight();
            }

            box.Column(c =>
            {
                c.Item().Text(french).Bold().FontSize(8);
                c.Item().Text(english).Italic().FontSize(7).FontColor(Muted);
            });
        }

        static IContainer BodyCell(IContainer cell) =>
            cell.BorderBottom(0.5f).BorderColor(Rule).PaddingVertical(3).PaddingHorizontal(4);
    }

    private static void ComposeTotals(IContainer container, ReceiptDocument receipt)
    {
        container.ShowEntire().AlignRight().Width(300).Column(column =>
        {
            Total(column, ReceiptMentions.FairMarketValueFr, ReceiptMentions.FairMarketValueEn, receipt.FairMarketValue, bold: false);
            Total(column, ReceiptMentions.AdvantageFr, ReceiptMentions.AdvantageEn, receipt.AdvantageAmount, bold: false);
            column.Item().LineHorizontal(1).LineColor(Primary);
            Total(column, ReceiptMentions.EligibleAmountFr, ReceiptMentions.EligibleAmountEn, receipt.EligibleAmount, bold: true);
        });

        static void Total(ColumnDescriptor column, string french, string english, decimal amount, bool bold) =>
            column.Item().PaddingVertical(2).Row(row =>
            {
                row.RelativeItem().Column(label =>
                {
                    var text = label.Item().Text(french);
                    if (bold)
                    {
                        text.Bold();
                    }

                    label.Item().Text(english).Italic().FontSize(7).FontColor(Muted);
                });
                var value = row.ConstantItem(90).AlignRight().Text(FormatMoney(amount));
                if (bold)
                {
                    value.Bold().FontSize(11);
                }
            });
    }

    private static void ComposeSignature(IContainer container, ReceiptDocument receipt)
    {
        container.PaddingTop(10).Row(row =>
        {
            row.RelativeItem().AlignBottom().Column(cra =>
            {
                cra.Item().Text($"{ReceiptMentions.CraFr} / {ReceiptMentions.CraEn} :").FontColor(Muted);
                cra.Item().Text(receipt.Issuer.CraWebsite).Bold();
            });

            row.ConstantItem(220).Column(signature =>
            {
                var space = signature.Item().Height(36).AlignCenter().AlignBottom();
                if (receipt.Signature is { } image)
                {
                    space.Image(image).FitArea();
                }

                signature.Item().LineHorizontal(0.75f).LineColor(Colors.Black);
                signature.Item().Text($"{ReceiptMentions.SignatureFr} / {ReceiptMentions.SignatureEn}").FontColor(Muted);
                signature.Item().Text(receipt.Issuer.SignatoryName).Bold();
                if (!string.IsNullOrWhiteSpace(receipt.Issuer.SignatoryTitle))
                {
                    signature.Item().Text(receipt.Issuer.SignatoryTitle);
                }
            });
        });
    }

    private static void ComposeFooter(IContainer container, ReceiptDocument receipt)
    {
        container.BorderTop(0.5f).BorderColor(Rule).PaddingTop(4).Row(row =>
        {
            row.RelativeItem().Text($"{receipt.Issuer.LegalName} | {ReceiptMentions.SerialNumberFr} {receipt.ReceiptNumber ?? ReceiptMentions.NumberToBeAssigned}")
                .FontSize(7)
                .FontColor(Muted);
            row.ConstantItem(80).AlignRight().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(7).FontColor(Muted));
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        });
    }

    private static NumberFormatInfo CreateFrenchNumbers()
    {
        var numbers = (NumberFormatInfo)CultureInfo.GetCultureInfo("fr-CA").NumberFormat.Clone();
        // A no-break space keeps 1 234,56 $ on one line, and Lato has the glyph, unlike the narrow no-break space of recent ICU.
        numbers.NumberGroupSeparator = " ";
        numbers.NumberDecimalSeparator = ",";
        return numbers;
    }

    [GeneratedRegex("\"(.*)\"", RegexOptions.Singleline)]
    private static partial Regex QuotedText();
}
