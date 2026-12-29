using System.Globalization;

using ClosedXML.Excel;

namespace MoissonMontreal.Api.Catalog;

/// <summary>
/// Reading helpers shared by every Business Central export: opening the file, finding columns by their header and reading
/// cells. A formula is never calculated: only the value Excel saved with the file is read, so a cell can never run code.
/// </summary>
public static class BusinessCentralWorkbook
{
    /// <summary>
    /// Opens an Excel file.
    /// </summary>
    /// <exception cref="BusinessCentralExportException">The file is not a valid Excel file.</exception>
    public static XLWorkbook Open(Stream file)
    {
        try
        {
            return new XLWorkbook(file);
        }
        // ClosedXML throws several exception types for a damaged or non-Excel file, so they are all turned into one clear message.
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new BusinessCentralExportException("The file is not a valid Excel (.xlsx) file.", exception);
        }
    }

    /// <summary>
    /// Finds a sheet by its name.
    /// </summary>
    /// <exception cref="BusinessCentralExportException">The file does not have this sheet.</exception>
    public static IXLWorksheet Sheet(XLWorkbook workbook, string sheetName) =>
        workbook.TryGetWorksheet(sheetName, out var sheet)
            ? sheet
            : throw new BusinessCentralExportException($"The file does not have a sheet named {sheetName}.");

    /// <summary>
    /// Finds each required column by its header in the first row, so the import keeps working if Business Central adds or
    /// moves columns. The straight and curly apostrophes are treated as the same character, since Business Central uses both.
    /// </summary>
    /// <exception cref="BusinessCentralExportException">A required column is missing.</exception>
    public static IReadOnlyDictionary<string, int> FindColumns(IXLWorksheet sheet, IReadOnlyList<string> requiredHeaders)
    {
        var positions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in sheet.Row(1).CellsUsed())
        {
            positions.TryAdd(NormalizeHeader(ReadText(cell)), cell.Address.ColumnNumber);
        }

        var missing = requiredHeaders.Where(header => !positions.ContainsKey(NormalizeHeader(header))).ToList();
        if (missing.Count > 0)
        {
            throw new BusinessCentralExportException($"The {sheet.Name} sheet is missing these columns: {string.Join(", ", missing)}.");
        }

        return requiredHeaders.ToDictionary(header => header, header => positions[NormalizeHeader(header)]);
    }

    /// <summary>
    /// Reads a cell as text, without the spaces around it.
    /// </summary>
    public static string ReadText(IXLCell cell) =>
        SavedValue(cell).ToString(CultureInfo.InvariantCulture).Trim();

    /// <summary>
    /// Reads the value saved in a cell. For a formula, it is the last result calculated by Excel.
    /// </summary>
    public static XLCellValue SavedValue(IXLCell cell) => cell.HasFormula ? cell.CachedValue : cell.Value;

    /// <summary>
    /// Describes the Excel error of a cell, such as #N/A.
    /// </summary>
    /// <returns>The message, or null when the cell has no error.</returns>
    public static string? ExcelError(IXLCell cell, string header)
    {
        var value = SavedValue(cell);
        return value.IsError ? $"The {header} cell contains the Excel error {value.ToString(CultureInfo.InvariantCulture)}." : null;
    }

    private static string NormalizeHeader(string header) => header.Replace('’', '\'').Trim();
}
