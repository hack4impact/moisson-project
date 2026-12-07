using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Receipts;

public sealed record AppliedReceiptAction(
    ReceiptStatusChange Change,
    string? ReceiptNumber,
    IReadOnlyList<ReceiptAction> AllowedActions);
