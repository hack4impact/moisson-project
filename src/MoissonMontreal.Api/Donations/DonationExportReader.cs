using System.Globalization;

using ClosedXML.Excel;

using MoissonMontreal.Api.Catalog;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Api.Donations;

/// <summary>
/// Reads the lines of a purchase order exported from Business Central to Excel (sheet Lignes), the format of the real export
/// described in docs/database/donation-imports.md. Every row is checked and every problem is reported with its row number;
/// the reader never stops at the first bad row. Cells are read as text through <see cref="BusinessCentralWorkbook"/>, so a
/// formula is never calculated.
/// </summary>
public static class DonationExportReader
{
    /// <summary>
    /// Sheet that holds the lines.
    /// </summary>
    public const string SheetName = "Lignes";

    /// <summary>
    /// Column of the line type.
    /// </summary>
    public const string TypeHeader = "Type";

    /// <summary>
    /// Column of the item code.
    /// </summary>
    public const string CodeHeader = "N°";

    /// <summary>
    /// Column of the description.
    /// </summary>
    public const string NameHeader = "Description";

    /// <summary>
    /// Column of the quantity.
    /// </summary>
    public const string QuantityHeader = "Quantité";

    /// <summary>
    /// Column of the unit.
    /// </summary>
    public const string UnitHeader = "Code d'unité de mesure";

    /// <summary>
    /// Column of the quality.
    /// </summary>
    public const string QualityHeader = "Qualité du test";

    /// <summary>
    /// Column of the total weight of the line in kg, which is optional.
    /// </summary>
    public const string WeightHeader = "Poids de la ligne";

    /// <summary>
    /// Column of the line number, which is optional.
    /// </summary>
    public const string LineNumberHeader = "N° ligne";

    private const string ItemType = "Article";

    private const int QuantityDecimals = 2;

    private const decimal LargestQuantity = 9_999_999_999.99m;

    /// <summary>
    /// Reads and checks every row of the file. A line counted in another unit than kg, such as cases, is read with the weight
    /// Business Central gives for the line.
    /// </summary>
    /// <param name="file">Excel file.</param>
    /// <param name="defaultQuality">Quality of the lines that have none, such as Bon, or null to reject them.</param>
    /// <exception cref="BusinessCentralExportException">The file is not Excel, or its sheet or a column is missing.</exception>
    public static DonationExport Read(Stream file, string? defaultQuality = null)
    {
        using var workbook = BusinessCentralWorkbook.Open(file);
        var sheet = BusinessCentralWorkbook.Sheet(workbook, SheetName);
        var columns = BusinessCentralWorkbook.FindColumns(
            sheet, [TypeHeader, CodeHeader, NameHeader, QuantityHeader, UnitHeader, QualityHeader]);
        var lineNumberColumn = FindOptionalColumn(sheet, LineNumberHeader);
        var weightColumn = FindOptionalColumn(sheet, WeightHeader);

        var lines = new List<DonationExportLine>();
        var errors = new List<DonationImportErrorDto>();
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var rowsRead = 0;
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            var row = sheet.Row(rowNumber);
            if (row.CellsUsed().All(cell => BusinessCentralWorkbook.ReadText(cell).Length == 0))
            {
                continue;
            }

            rowsRead++;
            var code = Text(row, columns[CodeHeader]);

            // Counted before the checks, so a rejected row keeps its place: once it is fixed and the file imported again,
            // the rows of the same item after it keep the key they had.
            var position = occurrences[code] = occurrences.GetValueOrDefault(code) + 1;
            var excelErrors = columns
                .Select(column => BusinessCentralWorkbook.ExcelError(row.Cell(column.Value), column.Key))
                .OfType<string>()
                .ToList();
            if (excelErrors.Count > 0)
            {
                errors.Add(Error(rowNumber, DonationImportErrorCode.ExcelError, string.Join(" ", excelErrors), null));
                continue;
            }

            var type = Text(row, columns[TypeHeader]);
            if (!string.Equals(type, ItemType, StringComparison.OrdinalIgnoreCase))
            {
                var shownType = type.Length == 0 ? "empty" : type;
                errors.Add(Error(rowNumber, DonationImportErrorCode.NotAnItemLine, $"The line type is {shownType}, not {ItemType}, so it is not a donated item.", code));
                continue;
            }

            var lineError = CheckLine(row, rowNumber, columns, code, defaultQuality, out var quantity, out var quality);
            if (lineError is not null)
            {
                errors.Add(lineError);
                continue;
            }

            var lineKey = lineNumberColumn is { } column && Text(row, column) is { Length: > 0 } lineNumber
                ? $"line-{lineNumber}"
                : $"{code}#{position}";

            var unit = Text(row, columns[UnitHeader]);
            if (!string.Equals(unit, DonationImporter.PriceUnit, StringComparison.OrdinalIgnoreCase)
                && weightColumn is { } weightCell && ReadWeight(row.Cell(weightCell)) is { } weight)
            {
                quantity = weight;
                unit = DonationImporter.PriceUnit;
            }

            lines.Add(new DonationExportLine(
                rowNumber,
                lineKey,
                code,
                Text(row, columns[NameHeader]),
                quantity,
                unit,
                quality));
        }

        return new DonationExport(rowsRead, lines, errors);
    }

    private static DonationImportErrorDto? CheckLine(
        IXLRow row, int rowNumber, IReadOnlyDictionary<string, int> columns, string code, string? defaultQuality,
        out decimal quantity, out string quality)
    {
        quantity = 0;
        quality = Text(row, columns[QualityHeader]) is { Length: > 0 } written ? written : defaultQuality ?? string.Empty;
        if (code.Length == 0)
        {
            return Error(rowNumber, DonationImportErrorCode.MissingItemCode, $"The {CodeHeader} cell is empty, so the item cannot be found.", null);
        }

        var quantityCell = BusinessCentralWorkbook.SavedValue(row.Cell(columns[QuantityHeader]));
        if (quantityCell.IsBlank || Text(row, columns[QuantityHeader]).Length == 0)
        {
            return Error(rowNumber, DonationImportErrorCode.MissingQuantity, "The quantity is empty.", code);
        }

        if (!TryReadQuantity(quantityCell, out quantity))
        {
            return Error(rowNumber, DonationImportErrorCode.InvalidQuantity, $"The quantity {Text(row, columns[QuantityHeader])} is not a number with at most {QuantityDecimals} decimals.", code);
        }

        if (quantity <= 0)
        {
            return Error(rowNumber, DonationImportErrorCode.NegativeQuantity, $"The quantity is {quantity.ToString(CultureInfo.InvariantCulture)}. A return or an empty line cannot be imported as a donation.", code);
        }

        if (Text(row, columns[UnitHeader]).Length == 0)
        {
            return Error(rowNumber, DonationImportErrorCode.MissingUnit, "The unit is empty.", code);
        }

        if (quality.Length == 0)
        {
            return Error(rowNumber, DonationImportErrorCode.MissingQuality, "The quality is empty, so the value cannot be calculated.", code);
        }

        if (!BusinessCentralQuality.TryGetQualityClass(quality, out _))
        {
            return Error(rowNumber, DonationImportErrorCode.UnknownQuality, $"The quality {quality} is not one of {string.Join(", ", BusinessCentralQuality.KnownValues)}.", code);
        }

        return null;
    }

    /// <summary>
    /// Reads the weight of a line, rounded to 2 decimals because Business Central calculates it with more.
    /// </summary>
    /// <returns>The weight, or null when the cell has no positive number.</returns>
    private static decimal? ReadWeight(IXLCell cell)
    {
        var saved = BusinessCentralWorkbook.SavedValue(cell);
        if (saved.IsBlank || !TryReadNumber(saved, out var weight))
        {
            return null;
        }

        weight = Math.Round(weight, QuantityDecimals, MidpointRounding.AwayFromZero);
        return weight > 0 ? weight : null;
    }

    private static bool TryReadQuantity(XLCellValue cell, out decimal quantity) =>
        TryReadNumber(cell, out quantity) && quantity == Math.Round(quantity, QuantityDecimals);

    /// <summary>
    /// Reads a quantity saved as a number, or as text with a dot or a comma as decimal separator (48.5 or 48,5).
    /// A number Excel saved in binary is rounded to 10 decimals first, so 0.1 + 0.2 saved as 0.30000000000000004 reads as 0.3.
    /// </summary>
    private static bool TryReadNumber(XLCellValue cell, out decimal quantity)
    {
        quantity = 0;
        if (cell.IsNumber)
        {
            var number = cell.GetNumber();
            if (double.IsNaN(number) || Math.Abs(number) > (double)LargestQuantity)
            {
                return false;
            }

            quantity = Math.Round((decimal)number, 10);
        }
        else
        {
            var text = cell.ToString(CultureInfo.InvariantCulture).Trim().Replace(',', '.');
            if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out quantity))
            {
                return false;
            }
        }

        return Math.Abs(quantity) <= LargestQuantity;
    }

    private static int? FindOptionalColumn(IXLWorksheet sheet, string header)
    {
        try
        {
            return BusinessCentralWorkbook.FindColumns(sheet, [header])[header];
        }
        catch (BusinessCentralExportException)
        {
            return null;
        }
    }

    private static string Text(IXLRow row, int column) => BusinessCentralWorkbook.ReadText(row.Cell(column));

    private static DonationImportErrorDto Error(int rowNumber, DonationImportErrorCode code, string message, string? itemCode) =>
        new(rowNumber, code, message, string.IsNullOrEmpty(itemCode) ? null : itemCode);
}

/// <summary>
/// Rows read from a Business Central file.
/// </summary>
/// <param name="RowsRead">Number of rows that are not empty.</param>
/// <param name="Lines">Valid rows.</param>
/// <param name="Errors">Rejected rows.</param>
public record DonationExport(int RowsRead, IReadOnlyList<DonationExportLine> Lines, IReadOnlyList<DonationImportErrorDto> Errors);

/// <summary>
/// A valid row of a Business Central file.
/// </summary>
/// <param name="RowNumber">Number of the row in the Excel file.</param>
/// <param name="LineKey">Identifies the line within its purchase order: the Business Central line number when the export
/// has one, otherwise the item code and its position among the rows with that code, rejected rows included (1000112#2 is
/// the second Poivron row).</param>
/// <param name="ItemCode">Business Central code of the item.</param>
/// <param name="Description">Description of the line.</param>
/// <param name="Quantity">Quantity received, or weight of the line when it is counted in another unit than kg.</param>
/// <param name="Unit">Unit of the quantity.</param>
/// <param name="Quality">Quality written in Business Central, such as Bon, or the one chosen for the lines that have none.</param>
public record DonationExportLine(
    int RowNumber,
    string LineKey,
    string ItemCode,
    string Description,
    decimal Quantity,
    string Unit,
    string Quality);
