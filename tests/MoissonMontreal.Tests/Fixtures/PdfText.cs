using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace MoissonMontreal.Tests.Fixtures;

/// <summary>
/// Reads a PDF the way a person or a search tool would: the text of each page, with every run of spaces, line breaks and
/// no-break spaces made one space, and the size of each page in points.
/// </summary>
public sealed partial class PdfText
{
    private PdfText(IReadOnlyList<string> pages, IReadOnlyList<(double Width, double Height)> sizes, bool fontsEmbedded, int imageCount)
    {
        Pages = pages;
        PageSizes = sizes;
        FontsEmbedded = fontsEmbedded;
        ImageCount = imageCount;
    }

    public IReadOnlyList<string> Pages { get; }

    public IReadOnlyList<(double Width, double Height)> PageSizes { get; }

    public bool FontsEmbedded { get; }

    public int ImageCount { get; }

    public string All => string.Join(" ", Pages);

    public static PdfText Read(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        var pages = document.GetPages().ToList();
        var raw = Encoding.Latin1.GetString(pdf);
        return new PdfText(
            [.. pages.Select(p => Normalize(ContentOrderTextExtractor.GetText(p)))],
            [.. pages.Select(p => (p.Width, p.Height))],
            raw.Contains("/FontFile", StringComparison.Ordinal),
            pages.Sum(p => p.GetImages().Count()));
    }

    public static string Normalize(string text) => Spaces().Replace(text, " ").Trim();

    [GeneratedRegex(@"[\s  ]+")]
    private static partial Regex Spaces();
}
