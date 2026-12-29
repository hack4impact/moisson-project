namespace MoissonMontreal.Core.Donations;

/// <summary>
/// The same file was already imported, and the employee did not confirm that they want to import it again.
/// </summary>
/// <param name="previousImportId">Identifier of the earlier import.</param>
/// <param name="importedAt">When the file was imported.</param>
/// <param name="importedBy">Name of the employee who imported it.</param>
public class DuplicateDonationImportException(Guid previousImportId, DateTimeOffset importedAt, string importedBy)
    : Exception($"This file was already imported on {importedAt:yyyy-MM-dd HH:mm} UTC by {importedBy}. Send confirmDuplicate=true to import it again: lines already imported are skipped, so no donation is created twice.")
{
    /// <summary>
    /// Identifier of the earlier import.
    /// </summary>
    public Guid PreviousImportId { get; } = previousImportId;

    /// <summary>
    /// When the file was imported.
    /// </summary>
    public DateTimeOffset ImportedAt { get; } = importedAt;

    /// <summary>
    /// Name of the employee who imported it.
    /// </summary>
    public string ImportedBy { get; } = importedBy;
}
