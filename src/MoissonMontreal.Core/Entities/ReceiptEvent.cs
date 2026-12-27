namespace MoissonMontreal.Core.Entities;

/// <summary>
/// One change made to the content of a receipt before it is issued. With <see cref="ReceiptStatusChange"/>, it forms the audit
/// log of the receipt. Rows are only added: the database refuses to change or delete them.
/// </summary>
public class ReceiptEvent
{
    /// <summary>
    /// Longest name of a food item kept in the log.
    /// </summary>
    public const int ItemNameMaxLength = 255;

    /// <summary>
    /// Longest text of the values before and after a change.
    /// </summary>
    public const int ValuesMaxLength = 100;

    /// <summary>
    /// Identifier of the event.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identifier of the receipt.
    /// </summary>
    public Guid ReceiptId { get; set; }

    /// <summary>
    /// The receipt.
    /// </summary>
    public Receipt Receipt { get; set; } = null!;

    /// <summary>
    /// What was done.
    /// </summary>
    public ReceiptEventKind Kind { get; set; }

    /// <summary>
    /// The food item concerned, or null when the event is about the whole receipt.
    /// </summary>
    public Guid? FoodItemId { get; set; }

    /// <summary>
    /// Name of the food item at that time.
    /// </summary>
    public string? ItemName { get; set; }

    /// <summary>
    /// Quantity, quality class and percentage before the change, such as "12.50 KG, B, 50 %".
    /// </summary>
    public string? OldValues { get; set; }

    /// <summary>
    /// Quantity, quality class and percentage after the change.
    /// </summary>
    public string? NewValues { get; set; }

    /// <summary>
    /// Identifier of the employee who made the change.
    /// </summary>
    public int UserId { get; set; }

    /// <summary>
    /// The employee who made the change.
    /// </summary>
    public User User { get; set; } = null!;

    /// <summary>
    /// Date and time of the change.
    /// </summary>
    public DateTimeOffset OccurredAt { get; set; }
}

/// <summary>
/// What was done to the content of a receipt. Stored by name in the database.
/// </summary>
public enum ReceiptEventKind
{
    /// <summary>
    /// The receipt was prepared.
    /// </summary>
    Created,

    /// <summary>
    /// A food item was added to the draft.
    /// </summary>
    LineAdded,

    /// <summary>
    /// The quantity or the quality of a food item was corrected.
    /// </summary>
    LineChanged,

    /// <summary>
    /// A food item was taken off the draft.
    /// </summary>
    LineRemoved,
}
