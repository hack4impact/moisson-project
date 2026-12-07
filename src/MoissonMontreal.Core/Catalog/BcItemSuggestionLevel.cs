using System.Text.Json.Serialization;

namespace MoissonMontreal.Core.Catalog;

/// <summary>
/// How a catalog item was found for a Business Central item, from the surest to the least sure.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<BcItemSuggestionLevel>))]
public enum BcItemSuggestionLevel
{
    ExactCode,
    SameName,
    SimilarName,
}
