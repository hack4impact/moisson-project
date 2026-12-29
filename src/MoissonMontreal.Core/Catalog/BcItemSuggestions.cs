using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Core.Catalog;

/// <summary>
/// Proposes catalog items for a Business Central item: first by the same code, then by the same name once normalized,
/// then by a similar name. A proposal is never saved here: a person must confirm it, because similar names can hide
/// different units or sizes.
/// </summary>
public static partial class BcItemSuggestions
{
    /// <summary>
    /// Most catalog items proposed for one Business Central item.
    /// </summary>
    public const int MaxSuggestions = 5;

    /// <summary>
    /// Lowest trigram similarity kept for a similar name. 0.3 is the default threshold of PostgreSQL pg_trgm.
    /// </summary>
    public const double MinSimilarity = 0.3;

    private const int SureScore = 100;

    /// <summary>
    /// Returns at most <see cref="MaxSuggestions"/> active catalog items for a Business Central item, the surest first.
    /// A catalog item appears once, at its surest level.
    /// </summary>
    /// <param name="code">Business Central item code.</param>
    /// <param name="description">Business Central description, or null when unknown.</param>
    /// <param name="unit">Unit of the Business Central line, or null when unknown.</param>
    /// <param name="catalogItems">Catalog items to choose from. Inactive ones are ignored.</param>
    public static IReadOnlyList<BcItemSuggestionDto> Suggest(
        string code,
        string? description,
        string? unit,
        IEnumerable<CatalogItem> catalogItems)
    {
        ArgumentNullException.ThrowIfNull(catalogItems);

        var trimmedCode = code.Trim();
        var normalizedName = Normalize(description ?? string.Empty);
        var suggestions = new List<BcItemSuggestionDto>();
        foreach (var item in catalogItems.Where(c => c.IsActive))
        {
            var normalizedItemName = Normalize(item.Name);
            if (string.Equals(item.BusinessCentralCode.Trim(), trimmedCode, StringComparison.OrdinalIgnoreCase))
            {
                suggestions.Add(ToDto(item, BcItemSuggestionLevel.ExactCode, SureScore, description, unit));
            }
            else if (normalizedName.Length == 0)
            {
                continue;
            }
            else if (normalizedItemName == normalizedName)
            {
                suggestions.Add(ToDto(item, BcItemSuggestionLevel.SameName, SureScore, description, unit));
            }
            else if (Similarity(normalizedName, normalizedItemName) is var similarity and >= MinSimilarity)
            {
                var score = Math.Min(SureScore - 1, (int)Math.Round(similarity * 100, MidpointRounding.AwayFromZero));
                suggestions.Add(ToDto(item, BcItemSuggestionLevel.SimilarName, score, description, unit));
            }
        }

        return
        [
            .. suggestions
                .OrderBy(s => s.Level)
                .ThenByDescending(s => s.Score)
                .ThenBy(s => s.Name, StringComparer.Ordinal)
                .Take(MaxSuggestions),
        ];
    }

    /// <summary>
    /// Puts a name in a form where small differences do not count: lower case, no accents, no punctuation, single spaces.
    /// For example, "Citron-Lime  (Bio)" becomes "citron lime bio".
    /// </summary>
    public static string Normalize(string name)
    {
        var builder = new StringBuilder(name.Length);
        foreach (var character in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : ' ');
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// Trigram similarity of two normalized names, from 0 (nothing in common) to 1 (same trigrams), computed like the
    /// similarity function of PostgreSQL pg_trgm: each word is padded with two spaces before and one after, cut into
    /// groups of 3 characters, and the score is the shared trigrams divided by all the different trigrams.
    /// </summary>
    public static double Similarity(string first, string second)
    {
        var firstTrigrams = Trigrams(first);
        var secondTrigrams = Trigrams(second);
        if (firstTrigrams.Count == 0 || secondTrigrams.Count == 0)
        {
            return 0;
        }

        var shared = firstTrigrams.Count(secondTrigrams.Contains);
        return (double)shared / (firstTrigrams.Count + secondTrigrams.Count - shared);
    }

    private static HashSet<string> Trigrams(string normalizedName)
    {
        var trigrams = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in normalizedName.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var padded = $"  {word} ";
            for (var i = 0; i + 3 <= padded.Length; i++)
            {
                trigrams.Add(padded.Substring(i, 3));
            }
        }

        return trigrams;
    }

    private static BcItemSuggestionDto ToDto(CatalogItem item, BcItemSuggestionLevel level, int score, string? description, string? unit) => new(
        item.Id,
        item.Name,
        item.BusinessCentralCode,
        item.Unit,
        item.Category,
        item.QualityClassCode,
        level,
        score,
        UnitDiffers: !string.IsNullOrWhiteSpace(unit) && !string.Equals(unit.Trim(), item.Unit.Trim(), StringComparison.OrdinalIgnoreCase),
        SizeDiffers: description is not null && !Numbers(description).SetEquals(Numbers(item.Name)));

    private static HashSet<string> Numbers(string name) =>
        [.. NumberPattern().Matches(name).Select(match => match.Value.Replace(',', '.'))];

    [GeneratedRegex(@"\d+(?:[.,]\d+)?")]
    private static partial Regex NumberPattern();
}
