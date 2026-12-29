namespace MoissonMontreal.Core.Entities;

/// <summary>
/// Signature printed on the issued receipts. A new one is added when the signatory changes: a receipt keeps the one that was
/// used when it was issued. Kept in the database because the installer and the code are public.
/// </summary>
public class ReceiptSignature
{
    /// <summary>
    /// Largest image kept, in bytes.
    /// </summary>
    public const int ImageMaxBytes = 500_000;

    /// <summary>
    /// Identifier of the signature.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The signature, as a PNG image.
    /// </summary>
    public byte[] Image { get; set; } = [];

    /// <summary>
    /// When it was added. The receipts issued from then on have it.
    /// </summary>
    public DateTimeOffset AddedAt { get; set; }
}
