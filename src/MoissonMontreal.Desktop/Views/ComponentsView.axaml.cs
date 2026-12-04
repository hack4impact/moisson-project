using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Views;

/// <summary>
/// One color token, as shown on the component showcase.
/// </summary>
/// <param name="Name">Key of the token, such as <c>Color.Primary</c>.</param>
/// <param name="Brush">Brush painted in the swatch.</param>
/// <param name="Hex">Value of the token, such as <c>#1F5FAD</c>.</param>
public sealed record ColorToken(string Name, IBrush Brush, string Hex);

/// <summary>
/// Component showcase. Its logic is in <see cref="ComponentsViewModel"/>.
/// </summary>
public partial class ComponentsView : UserControl
{
    /// <summary>
    /// Creates the view from its XAML and lists the color tokens of the app.
    /// </summary>
    public ComponentsView()
    {
        InitializeComponent();
        ColorList.ItemsSource = ReadColorTokens();
    }

    /// <summary>
    /// Reads every color token loaded by the app, in the order of Tokens.axaml.
    /// </summary>
    /// <returns>The color tokens, or an empty list when the app resources are not loaded.</returns>
    private static IReadOnlyList<ColorToken> ReadColorTokens()
    {
        var dictionaries = Application.Current?.Resources.MergedDictionaries
            .Select(merged => merged is ResourceInclude include ? include.Loaded : merged)
            .OfType<IResourceDictionary>() ?? [];

        return dictionaries
            .SelectMany(dictionary => dictionary)
            .Where(entry => entry.Key is string key && key.StartsWith("Color.") && entry.Value is Color)
            .Select(entry => (Name: (string)entry.Key, Color: (Color)entry.Value!))
            .Select(token => new ColorToken(token.Name, new SolidColorBrush(token.Color), ToHex(token.Color)))
            .ToList();
    }

    /// <summary>
    /// Writes a color as it is written in Tokens.axaml: <c>#RRGGBB</c>, or <c>#AARRGGBB</c> when it is transparent.
    /// </summary>
    /// <param name="color">Color to write.</param>
    /// <returns>The color in hexadecimal.</returns>
    private static string ToHex(Color color) => color.A == 255
        ? $"#{color.R:X2}{color.G:X2}{color.B:X2}"
        : $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";
}
