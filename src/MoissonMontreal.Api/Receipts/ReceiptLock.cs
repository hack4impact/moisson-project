using Microsoft.EntityFrameworkCore;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Locks a receipt until the end of the transaction, so two employees never change it at the same time.
/// </summary>
public static class ReceiptLock
{
    /// <summary>
    /// Reads the receipt and locks its row. Waits when another transaction holds it.
    /// </summary>
    /// <param name="db">Database context, with a transaction already started.</param>
    /// <param name="receiptId">Identifier of the receipt.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The receipt as it is once the lock is taken.</returns>
    /// <exception cref="ReceiptNotFoundException">The receipt does not exist.</exception>
    public static async Task<Receipt> TakeAsync(MoissonDbContext db, Guid receiptId, CancellationToken cancellationToken) =>
        (await db.Receipts
            .FromSql($"SELECT * FROM receipts WHERE id = {receiptId} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken))
        .SingleOrDefault()
        ?? throw new ReceiptNotFoundException(receiptId);
}
