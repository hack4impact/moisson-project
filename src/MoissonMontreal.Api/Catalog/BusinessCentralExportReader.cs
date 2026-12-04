using System.Globalization;

using ClosedXML.Excel;

using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Api.Catalog;

/// <summary>
/// Reads the item list (Articles) exported from Business Central to Excel, and turns each inventory item into a catalog row.
/// Only the code, the name and the base unit are read: the export has no category nor quality class, and its costs are not fair market values.
/// Columns are found by their header name, so the import keeps working if Business Central adds or moves columns.
/// Every cell is read as text, and a formula is never calculated: only the value Excel saved with the file is read.
/// </summary>
public static class BusinessCentralExportReader
{
    /// <summary>
    /// Name of the sheet that holds the items in a Business Central item list export.
    /// </summary>
    public const string SheetName = "Articles";

    /// <summary>
    /// Category given to a new catalog item, since the export has no category. Moisson Montréal corrects it by hand.
    /// </summary>
    public const string DefaultCategory = "To classify";

    /// <summary>
    /// Value of the Type column on an item that is food kept in stock. Other types, such as services, are not imported.
    /// </summary>
    private const string InventoryType = "Inventaire";

    /// <summary>
    /// Header of the column that says what kind of item it is.
    /// </summary>
    private const string TypeHeader = "Type";

    /// <summary>
    /// Header of the column that holds the Business Central code of the item.
    /// </summary>
    private const string CodeHeader = "N°";

    /// <summary>
    /// Header of the column that holds the name of the item.
    /// </summary>
    private const string NameHeader = "Description";

    /// <summary>
    /// Header of the column that holds the base unit of the item, such as KG, UN (unit) or CA (case). Prices are per this unit.
    /// </summary>
    private const string UnitHeader = "Unité de mesure de base";

    /// <summary>
    /// Reads every row of the export. Empty rows are skipped. Items whose type is not Inventaire, and rows with an Excel error
    /// such as #REF! in a required cell, are reported, not ignored.
    /// </summary>
    /// <param name="file">Content of the .xlsx file.</param>
    /// <returns>The inventory items as catalog rows, and the rows that could not be read.</returns>
    /// <exception cref="BusinessCentralExportException">The file is not an Excel file, has no Articles sheet, or misses a required column.</exception>
    public static BusinessCentralExport Read(Stream file)
    {
        using var workbook = BusinessCentralWorkbook.Open(file);
        var sheet = BusinessCentralWorkbook.Sheet(workbook, SheetName);
        var positions = BusinessCentralWorkbook.FindColumns(sheet, [TypeHeader, CodeHeader, NameHeader, UnitHeader]);
        var columns = new ExportColumns(
            Type: positions[TypeHeader],
            Code: positions[CodeHeader],
            Name: positions[NameHeader],
            Unit: positions[UnitHeader]);
        var rows = new List<CatalogImportRow>();
        var errors = new List<CatalogImportError>();
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            var line = sheet.Row(rowNumber);
            var type = ReadText(line.Cell(columns.Type));
            var code = ReadText(line.Cell(columns.Code));
            var name = ReadText(line.Cell(columns.Name));
            var unit = ReadText(line.Cell(columns.Unit));

            var excelErrors = FindExcelErrors(line, columns);
            if (excelErrors.Count > 0)
            {
                var shownCode = BusinessCentralWorkbook.SavedValue(line.Cell(columns.Code)).IsError ? string.Empty : code;
                errors.Add(new CatalogImportError(rowNumber, shownCode, string.Join(" ", excelErrors)));
                continue;
            }

            if (type.Length == 0 && code.Length == 0 && name.Length == 0 && unit.Length == 0)
            {
                continue;
            }

            if (!string.Equals(type, InventoryType, StringComparison.OrdinalIgnoreCase))
            {
                var shownType = type.Length == 0 ? "empty" : type;
                errors.Add(new CatalogImportError(rowNumber, code, $"The item type is {shownType}, not {InventoryType}, so it is not a food item."));
                continue;
            }

            // The export has no quality class. It stays empty until someone picks it, so a forgotten default never values a receipt.
            var item = new CatalogItemRequest(name, DefaultCategory, code, unit, QualityClass: null);
            rows.Add(new CatalogImportRow(rowNumber, item));
        }

        return new BusinessCentralExport(rows, errors);
    }

    private static string ReadText(IXLCell cell) => BusinessCentralWorkbook.ReadText(cell);

    /// <summary>
    /// Lists the required cells of a line that contain an Excel error, such as #REF! or #N/A, so the line is reported instead of
    /// importing an item named after the error.
    /// </summary>
    /// <param name="line">Row of the sheet.</param>
    /// <param name="columns">Column number of each required column.</param>
    /// <returns>One message per cell with an error, in column order. Empty when no cell has an error.</returns>
    private static List<string> FindExcelErrors(IXLRow line, ExportColumns columns)
    {
        (string Header, int Column)[] requiredCells =
        [
            (TypeHeader, columns.Type),
            (CodeHeader, columns.Code),
            (NameHeader, columns.Name),
            (UnitHeader, columns.Unit),
        ];

        return requiredCells
            .Select(cell => BusinessCentralWorkbook.ExcelError(line.Cell(cell.Column), cell.Header))
            .OfType<string>()
            .ToList();
    }

    private readonly record struct ExportColumns(int Type, int Code, int Name, int Unit);
}

/// <summary>
/// Content read from a Business Central export: the lines to import and the lines that could not be read.
/// </summary>
/// <param name="Rows">Inventory items, ready for <see cref="CatalogImporter"/>.</param>
/// <param name="Errors">Rows that could not be read or are not inventory items, with their row number and the reason.</param>
public record BusinessCentralExport(IReadOnlyList<CatalogImportRow> Rows, IReadOnlyList<CatalogImportError> Errors);

/// <summary>
/// Thrown when a whole Business Central export cannot be read, for example when it is not an Excel file or misses a required column.
/// A problem on a single line is reported in <see cref="BusinessCentralExport.Errors"/> instead.
/// </summary>
public class BusinessCentralExportException : Exception
{
    /// <summary>
    /// Creates the exception with a message that explains what is wrong with the file.
    /// </summary>
    /// <param name="message">Explanation shown to the person who imported the file.</param>
    public BusinessCentralExportException(string message) : base(message)
    {
    }

    /// <summary>
    /// Creates the exception with a message and the error that caused it.
    /// </summary>
    /// <param name="message">Explanation shown to the person who imported the file.</param>
    /// <param name="innerException">Error raised while opening the file.</param>
    public BusinessCentralExportException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
