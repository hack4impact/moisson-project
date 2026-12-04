namespace MoissonMontreal.Core.Donations;

public class DuplicateDonationImportException(Guid previousImportId, DateTimeOffset importedAt, string importedBy)
    : Exception($"This file was already imported on {importedAt:yyyy-MM-dd HH:mm} UTC by {importedBy}. Send confirmDuplicate=true to import it again: lines already imported are skipped, so no donation is created twice.")
{
    public Guid PreviousImportId { get; } = previousImportId;

    public DateTimeOffset ImportedAt { get; } = importedAt;

    public string ImportedBy { get; } = importedBy;
}
