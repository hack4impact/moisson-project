using System.Globalization;
using System.Xml.Linq;
using MoissonMontreal.Tests.Docs;

namespace MoissonMontreal.Tests.Design;

/// <summary>
/// Checks the color tokens of the desktop app against WCAG AA, and that the design docs show their current values.
/// </summary>
public class DesignTokenTests
{
    /// <summary>
    /// Minimum contrast of text and of the icons that carry meaning, WCAG 1.4.3.
    /// </summary>
    private const double Text = 4.5;

    /// <summary>
    /// Minimum contrast of field borders, focus outlines and other graphics needed to use a component, WCAG 1.4.11.
    /// </summary>
    private const double Graphic = 3.0;

    /// <summary>
    /// Every foreground and background the components put together, with the minimum contrast it needs.
    /// </summary>
    public static TheoryData<string, string, double> Pairs => new()
    {
        { "Color.Text", "Color.Background", Text },
        { "Color.Text", "Color.Surface", Text },
        { "Color.Text", "Color.SurfaceAlt", Text },
        { "Color.Text", "Color.Selection", Text },
        { "Color.TextMuted", "Color.Background", Text },
        { "Color.TextMuted", "Color.Surface", Text },
        { "Color.TextMuted", "Color.SurfaceAlt", Text },
        { "Color.OnPrimary", "Color.Primary", Text },
        { "Color.OnPrimary", "Color.PrimaryHover", Text },
        { "Color.OnPrimary", "Color.PrimaryPressed", Text },
        { "Color.OnDanger", "Color.Danger", Text },
        { "Color.OnDanger", "Color.DangerHover", Text },
        { "Color.DangerText", "Color.Background", Text },
        { "Color.DangerText", "Color.DangerSurface", Text },
        { "Color.SuccessText", "Color.SuccessSurface", Text },
        { "Color.WarningText", "Color.WarningSurface", Text },
        { "Color.InfoText", "Color.InfoSurface", Text },
        { "Color.BorderStrong", "Color.Background", Graphic },
        { "Color.Primary", "Color.Background", Graphic },
        { "Color.Danger", "Color.Background", Graphic },
        { "Color.Focus", "Color.Background", Graphic },
        { "Color.Focus", "Color.Surface", Graphic },
        { "Color.Focus", "Color.Selection", Graphic },
        { "Color.Danger", "Color.DangerSurface", Graphic },
        { "Color.Success", "Color.SuccessSurface", Graphic },
        { "Color.Warning", "Color.WarningSurface", Graphic },
        { "Color.Info", "Color.InfoSurface", Graphic },
        { "Color.PrimaryText", "Color.Background", Text },
        { "Color.PrimaryText", "Color.Surface", Text },
        { "Color.PrimaryText", "Color.SurfaceAlt", Text },
        { "Color.PrimaryText", "Color.Tab", Text },
        { "Color.PrimaryText", "Color.Panel", Text },
        { "Color.Primary", "Color.Surface", Text },
        { "Color.Text", "Color.Panel", Text },
        { "Color.Text", "Color.PanelField", Text },
        { "Color.TextMuted", "Color.PanelField", Graphic },
        { "Color.DangerText", "Color.Panel", Text },
        { "Color.DangerText", "Color.DangerBadge", Text },
    };

    /// <summary>
    /// Color tokens of Tokens.axaml, by key, as written in the file.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> Colors = ReadColors();

    /// <summary>
    /// Folder of the design docs.
    /// </summary>
    private static string DesignDocs => Path.Combine(RepositoryPaths.Root, "docs", "design");

    [Theory]
    [MemberData(nameof(Pairs))]
    public void ColorPair_MeetsWcagAa(string foreground, string background, double minimum)
    {
        var ratio = Contrast(Colors[foreground], Colors[background]);

        Assert.True(ratio >= minimum, $"{foreground} on {background} is {ratio:F2}:1, below {minimum}:1");
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void ContrastReport_ShowsTheCurrentRatioOfEveryPair(string foreground, string background, double minimum)
    {
        var report = File.ReadAllText(Path.Combine(DesignDocs, "contrast-report.md"));
        var ratio = Contrast(Colors[foreground], Colors[background]).ToString("F2", CultureInfo.InvariantCulture);

        Assert.Contains($"| `{foreground}` | `{background}` | {ratio}:1 | {minimum.ToString("0.0", CultureInfo.InvariantCulture)}:1 |", report);
    }

    [Fact]
    public void ComponentsPage_ListsEveryColorTokenWithItsValue()
    {
        var page = File.ReadAllText(Path.Combine(DesignDocs, "components.md"));

        Assert.NotEmpty(Colors);
        Assert.All(Colors, color => Assert.Contains($"| `{color.Key}` | `{color.Value}` |", page));
    }

    [Fact]
    public void Contrast_MatchesTheWcagFormula()
    {
        Assert.Equal(21.0, Contrast("#000000", "#FFFFFF"), 2);
        Assert.Equal(1.0, Contrast("#767676", "#767676"), 2);
        Assert.Equal(4.54, Contrast("#767676", "#FFFFFF"), 2);
    }

    /// <summary>
    /// Reads the color tokens of the desktop app.
    /// </summary>
    /// <returns>The value of each color token, such as <c>#1F5FAD</c>, by key.</returns>
    private static Dictionary<string, string> ReadColors()
    {
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        var tokens = XDocument.Load(Path.Combine(RepositoryPaths.Root, "src", "MoissonMontreal.Desktop", "Styles", "Tokens.axaml"));

        return tokens.Root!.Elements()
            .Where(element => element.Name.LocalName == "Color")
            .ToDictionary(element => (string)element.Attribute(xaml + "Key")!, element => element.Value.Trim());
    }

    /// <summary>
    /// Computes the WCAG contrast ratio of two opaque colors.
    /// </summary>
    /// <param name="first">First color, as <c>#RRGGBB</c>.</param>
    /// <param name="second">Second color, as <c>#RRGGBB</c>.</param>
    /// <returns>The ratio, from 1 to 21.</returns>
    private static double Contrast(string first, string second)
    {
        var (lighter, darker) = (Luminance(first), Luminance(second)) is var (a, b) && a > b ? (a, b) : (b, a);
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>
    /// Computes the relative luminance of an opaque color, as defined by WCAG.
    /// </summary>
    /// <param name="hex">Color as <c>#RRGGBB</c>.</param>
    /// <returns>The luminance, from 0 for black to 1 for white.</returns>
    private static double Luminance(string hex)
    {
        Assert.Matches("^#[0-9A-F]{6}$", hex);

        double Channel(int index)
        {
            var value = Convert.ToInt32(hex.Substring(1 + index * 2, 2), 16) / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(0) + 0.7152 * Channel(1) + 0.0722 * Channel(2);
    }
}
