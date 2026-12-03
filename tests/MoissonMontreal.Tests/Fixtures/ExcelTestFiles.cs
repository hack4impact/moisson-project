using System.IO.Compression;

namespace MoissonMontreal.Tests.Fixtures;

public static class ExcelTestFiles
{
    public static MemoryStream WithSavedFormulaValue(MemoryStream workbook, string cell, string savedValue, string valueType = "str")
    {
        var copy = new MemoryStream();
        workbook.CopyTo(copy);

        using (var zip = new ZipArchive(copy, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = zip.GetEntry("xl/worksheets/sheet1.xml")!;
            string xml;
            using (var reader = new StreamReader(entry.Open()))
            {
                xml = reader.ReadToEnd();
            }

            var cellStart = $"<x:c r=\"{cell}\" s=\"0\">";
            Assert.Contains(cellStart, xml);
            var cellIndex = xml.IndexOf(cellStart, StringComparison.Ordinal);
            var formulaEnd = xml.IndexOf("</x:f>", cellIndex, StringComparison.Ordinal) + "</x:f>".Length;
            xml = xml[..formulaEnd] + $"<x:v>{savedValue}</x:v>" + xml[formulaEnd..];
            xml = xml.Replace(cellStart, $"<x:c r=\"{cell}\" s=\"0\" t=\"{valueType}\">");

            entry.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("xl/worksheets/sheet1.xml").Open());
            writer.Write(xml);
        }

        copy.Position = 0;
        return copy;
    }
}
