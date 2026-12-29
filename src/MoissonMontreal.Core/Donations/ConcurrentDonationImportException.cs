namespace MoissonMontreal.Core.Donations;

/// <summary>
/// Two employees imported the same lines at the same time. The database refused the second import, so nothing of it was saved.
/// </summary>
/// <param name="innerException">Error of the database.</param>
public class ConcurrentDonationImportException(Exception innerException)
    : Exception("Some of these lines were imported by someone else at the same time. Nothing was saved: start the import again.", innerException);
