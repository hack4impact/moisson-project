using System.Text.Json.Serialization;

namespace MoissonMontreal.Core.Catalog;

/// <summary>
/// How a catalog item was found for a Business Central item, from the surest to the least sure.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<BcItemSuggestionLevel>))]
public enum BcItemSuggestionLevel
{
    /// <summary>
    /// Both items have the same Business Central code.
    /// </summary>
    ExactCode,
    /// <summary>
    /// Both items have the same name once normalized.
    /// </summary>
    SameName,
    /// <summary>
    /// The names look alike.
    /// </summary>
    SimilarName,
}
