namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A Business Central item that an import could not value because its code has no mapping yet.
/// </summary>
/// <param name="BusinessCentralCode">Business Central code of the item.</param>
/// <param name="Description">Label of the item on its most recent Business Central line, or null when unknown.</param>
/// <param name="Unit">Unit of the item on its most recent Business Central line, or null when unknown.</param>
/// <param name="Rows">Number of import rows rejected because this code has no mapping.</param>
/// <param name="LastSeenAt">When the most recent of those imports was made.</param>
public record UnmatchedBcItemDto(
    string BusinessCentralCode,
    string? Description,
    string? Unit,
    int Rows,
    DateTimeOffset LastSeenAt);
