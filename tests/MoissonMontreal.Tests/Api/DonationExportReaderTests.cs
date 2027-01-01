using System.Text;

using ClosedXML.Excel;

using MoissonMontreal.Api.Catalog;
using MoissonMontreal.Api.Donations;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Tests.Docs;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Api;

public class DonationExportReaderTests
{
    private static readonly object[] RealHeaders =
        ["Type", "N°", "Withholding Tax Prod. Post. Group", "Description", "Code d'emplacement", "Quantité", "Code d’unité de mesure", "Qualité du test", "Poids de la ligne"];

    [Fact]
    public void Read_ReadsTheItemLines_OfARealPurchaseOrderExport()
    {
        using var file = BuildExport(
            ["Article", "1000094", "", "Citron lime", "CDL", 48, "CA", "Bon"],
            ["Article", "1000112", "", "Poivron", "CDL", 100, "CA", "Moyen"],
            ["Article", "1000112", "", "Poivron", "CDL", 90, "CA", "Bon"]);

        var export = DonationExportReader.Read(file);

        Assert.Equal(3, export.RowsRead);
        Assert.Empty(export.Errors);
        Assert.Equal(
            [
                new DonationExportLine(2, "1000094#1", "1000094", "Citron lime", 48m, "CA", "Bon"),
                new DonationExportLine(3, "1000112#1", "1000112", "Poivron", 100m, "CA", "Moyen"),
                new DonationExportLine(4, "1000112#2", "1000112", "Poivron", 90m, "CA", "Bon"),
            ],
            export.Lines);
    }

    [Theory]
    [InlineData("CA", 778, 778, "KG")]
    [InlineData("CA", 259.33333, 259.33, "KG")]
    [InlineData("CA", "550,5", 550.5, "KG")]
    [InlineData("KG", 778, 48, "KG")]
    [InlineData("CA", 0, 48, "CA")]
    [InlineData("CA", "", 48, "CA")]
    [InlineData("CA", "abc", 48, "CA")]
    public void Read_UsesTheWeightOfTheLine_WhenItIsNotInKg(string unit, object weight, double expectedQuantity, string expectedUnit)
    {
        using var file = BuildExport(["Article", "1000094", "", "Citron lime", "CDL", 48, unit, "Bon", weight]);

        var line = Assert.Single(DonationExportReader.Read(file).Lines);

        Assert.Equal(((decimal)expectedQuantity, expectedUnit), (line.Quantity, line.Unit));
    }

    [Fact]
    public void Read_GivesTheChosenQuality_OnlyToTheLinesThatHaveNone()
    {
        using var file = BuildExport(
            ["Article", "1000665", "", "Produits variés", "CDL", 30, "KG", " "],
            ["Article", "1000094", "", "Citron lime", "CDL", 48, "KG", "Bon"]);

        var export = DonationExportReader.Read(file, "Moyen");

        Assert.Empty(export.Errors);
        Assert.Equal(["Moyen", "Bon"], export.Lines.Select(l => l.Quality));
    }

    [Fact]
    public void Read_ReadsTheAnonymizedSampleOfTheRealExport_WithoutABlockingError()
    {
        using var file = File.OpenRead(Path.Combine(RepositoryPaths.DatabaseDocs, "samples", "purchase-order-lines-anonymized.xlsx"));

        var export = DonationExportReader.Read(file);

        Assert.Equal(17, export.RowsRead);
        Assert.Equal(14, export.Lines.Count);
        Assert.Equal(
            Enumerable.Range(1, 8).Select(n => $"1000112#{n}"),
            export.Lines.Where(l => l.ItemCode == "1000112").Select(l => l.LineKey));
        Assert.Equal(
            [
                (16, DonationImportErrorCode.NotAnItemLine),
                (18, DonationImportErrorCode.NegativeQuantity),
                (19, DonationImportErrorCode.MissingQuality),
            ],
            export.Errors.Select(e => (e.RowNumber, e.Code)));
    }

    [Fact]
    public void Read_FindsTheColumnsByName_InAnyOrder()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Lignes");
        object[] headers = ["Qualité du test", "Code d'unité de mesure", "Quantité", "Description", "N°", "Type"];
        object[] values = ["Bon", "CA", 56, "Tomate", "1000110", "Article"];
        for (var column = 0; column < headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = XLCellValue.FromObject(headers[column]);
            sheet.Cell(2, column + 1).Value = XLCellValue.FromObject(values[column]);
        }

        var line = Assert.Single(DonationExportReader.Read(Save(workbook)).Lines);

        Assert.Equal(("1000110", "Tomate", 56m, "CA", "Bon"), (line.ItemCode, line.Description, line.Quantity, line.Unit, line.Quality));
    }

    [Fact]
    public void Read_UsesTheBusinessCentralLineNumber_WhenTheExportHasIt()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Lignes");
        object[][] rows =
        [
            ["N° ligne", "Type", "N°", "Description", "Quantité", "Code d'unité de mesure", "Qualité du test"],
            [20000, "Article", "1000112", "Poivron", 22, "CA", "Bon"],
        ];
        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
            {
                sheet.Cell(row + 1, column + 1).Value = XLCellValue.FromObject(rows[row][column]);
            }
        }

        var line = Assert.Single(DonationExportReader.Read(Save(workbook)).Lines);

        Assert.Equal("line-20000", line.LineKey);
    }

    [Fact]
    public void Read_KeepsTheKeyOfTheNextLines_WhenARejectedRowOfTheSameItemIsFixed()
    {
        using var withRejectedRow = BuildExport(
            ["Article", "1000112", "", "Poivron", "CDL", 100, "CA", ""],
            ["Article", "1000112", "", "Poivron", "CDL", 90, "CA", "Bon"]);
        using var withFixedRow = BuildExport(
            ["Article", "1000112", "", "Poivron", "CDL", 100, "CA", "Moyen"],
            ["Article", "1000112", "", "Poivron", "CDL", 90, "CA", "Bon"]);

        var before = DonationExportReader.Read(withRejectedRow);
        var after = DonationExportReader.Read(withFixedRow);

        Assert.Equal(["1000112#2"], before.Lines.Select(l => l.LineKey));
        Assert.Equal(["1000112#1", "1000112#2"], after.Lines.Select(l => l.LineKey));
    }

    [Fact]
    public void Read_ReportsEveryInvalidRow_WithItsRowNumberAndCode_AndKeepsTheValidRows()
    {
        using var file = BuildExport(
            ["Article", "1000094", "", "Citron lime", "CDL", 48, "CA", "Bon"],
            ["Article", "", "", "Sans code", "CDL", 10, "CA", "Bon"],
            ["Article", "1000112", "", "Poivron", "CDL", "", "CA", "Bon"],
            ["Article", "1000112", "", "Poivron", "CDL", "beaucoup", "CA", "Bon"],
            ["Article", "1000110", "", "Tomate", "CDL", -5, "CA", "Bon"],
            ["Article", "1000110", "", "Tomate", "CDL", 1.234, "CA", "Bon"],
            ["Article", "1000106", "", "Brocoli", "CDL", 32, "", "Bon"],
            ["Article", "1000106", "", "Brocoli", "CDL", 32, "CA", ""],
            ["Article", "1000106", "", "Brocoli", "CDL", 32, "CA", "Excellent"],
            ["Commentaire", "", "", "Livraison en retard", "", "", "", ""],
            ["Article", "1000071", "", "Fruits et Légumes variés", "CDL", 46, "CA", "Moyen"]);

        var export = DonationExportReader.Read(file);

        Assert.Equal(11, export.RowsRead);
        Assert.Equal(["1000094", "1000071"], export.Lines.Select(l => l.ItemCode));
        Assert.Equal(
            [
                (3, DonationImportErrorCode.MissingItemCode),
                (4, DonationImportErrorCode.MissingQuantity),
                (5, DonationImportErrorCode.InvalidQuantity),
                (6, DonationImportErrorCode.NegativeQuantity),
                (7, DonationImportErrorCode.InvalidQuantity),
                (8, DonationImportErrorCode.MissingUnit),
                (9, DonationImportErrorCode.MissingQuality),
                (10, DonationImportErrorCode.UnknownQuality),
                (11, DonationImportErrorCode.NotAnItemLine),
            ],
            export.Errors.Select(e => (e.RowNumber, e.Code)));
        Assert.All(export.Errors, e => Assert.False(string.IsNullOrWhiteSpace(e.Message)));
    }

    [Theory]
    [InlineData("48,5")]
    [InlineData("48.5")]
    [InlineData(" 48,50 ")]
    public void Read_AcceptsAQuantityWrittenWithACommaOrADot(string quantity)
    {
        using var file = BuildExport(["Article", "1000094", "", "Citron lime", "CDL", quantity, "CA", "Bon"]);

        Assert.Equal(48.5m, Assert.Single(DonationExportReader.Read(file).Lines).Quantity);
    }

    [Fact]
    public void Read_ReadsAQuantitySavedAsABinaryNumber_Exactly()
    {
        using var file = BuildExport(["Article", "1000094", "", "Citron lime", "CDL", 0.1 + 0.2, "CA", "Bon"]);

        Assert.Equal(0.3m, Assert.Single(DonationExportReader.Read(file).Lines).Quantity);
    }

    [Fact]
    public void Read_ReadsTheSavedValueOfAFormula_WithoutCalculatingIt()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Lignes");
        for (var column = 0; column < RealHeaders.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = XLCellValue.FromObject(RealHeaders[column]);
        }

        object[] values = ["Article", "1000094", "", null!, "CDL", 48, "CA", "Bon"];
        for (var column = 0; column < values.Length; column++)
        {
            if (values[column] is not null)
            {
                sheet.Cell(2, column + 1).Value = XLCellValue.FromObject(values[column]);
            }
        }

        sheet.Cell(2, 4).FormulaA1 = "\"Citron\" & \" lime\"";
        using var saved = Save(workbook);
        using var file = ExcelTestFiles.WithSavedFormulaValue(saved, "D2", "Nom enregistré");

        Assert.Equal("Nom enregistré", Assert.Single(DonationExportReader.Read(file).Lines).Description);
    }

    [Fact]
    public void Read_ReportsACellThatContainsAnExcelError()
    {
        using var file = BuildExport(["Article", "1000094", "", "Citron lime", "CDL", XLError.DivisionByZero, "CA", "Bon"]);

        var error = Assert.Single(DonationExportReader.Read(file).Errors);

        Assert.Equal((2, DonationImportErrorCode.ExcelError), (error.RowNumber, error.Code));
        Assert.Contains("#DIV/0!", error.Message);
    }

    [Fact]
    public void Read_SkipsEmptyRows()
    {
        using var file = BuildExport(
            ["Article", "1000094", "", "Citron lime", "CDL", 48, "CA", "Bon"],
            ["", "", "", "", "", "", "", ""],
            ["Article", "1000106", "", "Brocoli", "CDL", 32, "CA", "Bon"]);

        var export = DonationExportReader.Read(file);

        Assert.Equal(2, export.RowsRead);
        Assert.Equal([2, 4], export.Lines.Select(l => l.RowNumber));
    }

    [Fact]
    public void Read_ReturnsNoRows_WhenTheSheetOnlyHasItsHeaders()
    {
        using var file = BuildExport();

        var export = DonationExportReader.Read(file);

        Assert.Equal(0, export.RowsRead);
        Assert.Empty(export.Lines);
    }

    [Theory]
    [InlineData("Type;N°;Description;Quantité\nArticle;1000094;Citron lime;48")]
    [InlineData("This is not a spreadsheet")]
    public void Read_Throws_WhenTheFileIsNotAnExcelFile(string content)
    {
        using var file = new MemoryStream(Encoding.Latin1.GetBytes(content));

        var error = Assert.Throws<BusinessCentralExportException>(() => DonationExportReader.Read(file));

        Assert.Equal("The file is not a valid Excel (.xlsx) file.", error.Message);
    }

    [Fact]
    public void Read_Throws_WhenTheLinesSheetIsMissing()
    {
        using var workbook = new XLWorkbook();
        workbook.AddWorksheet("Articles").Cell(1, 1).Value = "Type";

        var error = Assert.Throws<BusinessCentralExportException>(() => DonationExportReader.Read(Save(workbook)));

        Assert.Equal("The file does not have a sheet named Lignes.", error.Message);
    }

    [Fact]
    public void Read_Throws_WhenAColumnIsMissing()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Lignes");
        object[] headers = ["Type", "N°", "Description", "Code d'unité de mesure"];
        for (var column = 0; column < headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = XLCellValue.FromObject(headers[column]);
        }

        var error = Assert.Throws<BusinessCentralExportException>(() => DonationExportReader.Read(Save(workbook)));

        Assert.Equal("The Lignes sheet is missing these columns: Quantité, Qualité du test.", error.Message);
    }

    private static MemoryStream BuildExport(params object[][] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Lignes");
        for (var column = 0; column < RealHeaders.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = XLCellValue.FromObject(RealHeaders[column]);
        }

        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
            {
                sheet.Cell(row + 2, column + 1).Value = XLCellValue.FromObject(rows[row][column]);
            }
        }

        return Save(workbook);
    }

    private static MemoryStream Save(XLWorkbook workbook)
    {
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }
}
