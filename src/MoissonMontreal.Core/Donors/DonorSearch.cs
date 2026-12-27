using System.Globalization;
using System.Text;

namespace MoissonMontreal.Core.Donors;

/// <summary>
/// Turns a donor name or a search into the form stored in the <c>search_name</c> column:
/// lowercase, without accents, and with one space between words. "Hélène  Tremblay" becomes "helene tremblay".
/// </summary>
public static class DonorSearch
{
    /// <summary>
    /// Removes the accents, puts the text in lowercase and keeps one space between words.
    /// </summary>
    /// <param name="text">Name or search typed by the user.</param>
    /// <returns>The normalized text, or an empty string when <paramref name="text"/> has no words.</returns>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var decomposed = text.Normalize(NormalizationForm.FormD);
        var withoutAccents = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                withoutAccents.Append(character);
            }
        }

        var words = withoutAccents.ToString()
            .Normalize(NormalizationForm.FormC)
            .ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words);
    }

    /// <summary>
    /// Splits a search into normalized words. A donor matches when its search name contains every word, in any order.
    /// </summary>
    /// <param name="search">Search typed by the user.</param>
    /// <returns>The words of the search, or an empty list when the search is empty.</returns>
    public static IReadOnlyList<string> Words(string? search) =>
        Normalize(search).Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
