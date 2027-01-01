using ClosedXML.Excel;

namespace MoissonMontreal.Tests.Fixtures;

public static class DonationExportFiles
{
    private static readonly object[] Headers =
        ["Type", "N°", "Withholding Tax Prod. Post. Group", "Description", "Code d'emplacement", "Quantité", "Code d’unité de mesure", "Qualité du test", "Poids de la ligne"];

    public static object[] Line(string code, string name, object quantity, string quality, string unit = "KG", object? weight = null) =>
        ["Article", code, "", name, "CDL", quantity, unit, quality, weight ?? ""];

    public static MemoryStream Export(params object[][] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Lignes");
        for (var column = 0; column < Headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = XLCellValue.FromObject(Headers[column]);
        }

        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
            {
                sheet.Cell(row + 2, column + 1).Value = XLCellValue.FromObject(rows[row][column]);
            }
        }

        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }
}
