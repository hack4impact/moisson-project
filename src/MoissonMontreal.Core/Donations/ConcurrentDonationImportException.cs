namespace MoissonMontreal.Core.Donations;

public class ConcurrentDonationImportException(Exception innerException)
    : Exception("Some of these lines were imported by someone else at the same time. Nothing was saved: start the import again.", innerException);
