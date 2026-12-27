namespace MoissonMontreal.Core.Entities;

/// <summary>
/// One food donation from a donor, including the date it was given and its quality grade.
/// </summary>
public class FoodItem
{
    /// <summary>
    /// Identifier of the food item, assigned by the database.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identifier of the donor who gave this item.
    /// </summary>
    public Guid DonorId { get; set; }

    /// <summary>
    /// Donor who gave this item.
    /// </summary>
    public Donor Donor { get; set; } = null!;

    /// <summary>
    /// Name of the donated food.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Amount donated, with up to two decimal places. Must be greater than zero.
    /// </summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// Unit of the quantity, as free text for now (for example kg).
    /// </summary>
    public string Unit { get; set; } = string.Empty;

    /// <summary>
    /// Calendar date of the donation.
    /// </summary>
    public DateOnly DonationDate { get; set; }

    /// <summary>
    /// Code of the quality class of this item, such as A, B or C. Must match an existing quality class.
    /// </summary>
    public string Quality { get; set; } = string.Empty;

    /// <summary>
    /// Quality class of this item, which gives the percentage of the price kept.
    /// </summary>
    public QualityClass QualityClass { get; set; } = null!;

    /// <summary>
    /// Identifier of the catalog item this donation is, which gives its price.
    /// Empty until the donation is matched to the catalog.
    /// </summary>
    public Guid? CatalogItemId { get; set; }

    /// <summary>
    /// Catalog item this donation is, or null until the donation is matched to the catalog.
    /// </summary>
    public CatalogItem? CatalogItem { get; set; }

    /// <summary>
    /// Date and time the item was added, set by the database.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Code of the item in Business Central, for a donation imported from Business Central. Empty otherwise.
    /// </summary>
    public string? BusinessCentralCode { get; set; }

    /// <summary>
    /// Price of one unit used to value the donation when it was imported, copied from the price grid so the value can be
    /// recalculated the same way even if the grid changes later. Empty for a donation that was not valued at import.
    /// </summary>
    public decimal? UnitPrice { get; set; }

    /// <summary>
    /// Date the copied price started to apply in the price grid.
    /// </summary>
    public DateOnly? PriceEffectiveDate { get; set; }

    /// <summary>
    /// Percentage of the price kept for the quality class when the donation was valued, copied like the price.
    /// </summary>
    public decimal? QualityPercent { get; set; }

    /// <summary>
    /// Value of the donation in dollars when it was imported: quantity × unit price × quality percentage, rounded to the cent.
    /// </summary>
    public decimal? Value { get; set; }

    /// <summary>
    /// Import that created this donation, or empty for a donation entered by hand.
    /// </summary>
    public Guid? DonationImportId { get; set; }

    /// <summary>
    /// Import that created this donation.
    /// </summary>
    public DonationImport? DonationImport { get; set; }

    /// <summary>
    /// Identifies the Business Central line this donation comes from, such as COMA-000295/1000112#2. Unique, so importing a
    /// line twice, from the same file or from two files that overlap, never creates a second donation.
    /// </summary>
    public string? SourceKey { get; set; }
}
