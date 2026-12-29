using Microsoft.EntityFrameworkCore;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// Entity Framework entry point to the PostgreSQL database.
/// </summary>
/// <param name="options">Options that set the database provider and connection string.</param>
public class MoissonDbContext(DbContextOptions<MoissonDbContext> options) : DbContext(options)
{
    /// <summary>
    /// Employees allowed to use the app.
    /// </summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>
    /// Department-based roles of the app.
    /// </summary>
    public DbSet<Role> Roles => Set<Role>();

    /// <summary>
    /// Donors stored in the database.
    /// </summary>
    public DbSet<Donor> Donors => Set<Donor>();

    /// <summary>
    /// Food items stored in the database.
    /// </summary>
    public DbSet<FoodItem> FoodItems => Set<FoodItem>();

    /// <summary>
    /// Imports of Business Central files.
    /// </summary>
    public DbSet<DonationImport> DonationImports => Set<DonationImport>();

    /// <summary>
    /// Rows rejected by the imports.
    /// </summary>
    public DbSet<DonationImportError> DonationImportErrors => Set<DonationImportError>();

    /// <summary>
    /// Tax receipts given to donors.
    /// </summary>
    public DbSet<Receipt> Receipts => Set<Receipt>();

    /// <summary>
    /// Food items on each receipt, with the price used to value them.
    /// </summary>
    public DbSet<ReceiptItem> ReceiptItems => Set<ReceiptItem>();

    /// <summary>
    /// Status changes of the receipts.
    /// </summary>
    public DbSet<ReceiptStatusChange> ReceiptStatusChanges => Set<ReceiptStatusChange>();

    /// <summary>
    /// Changes made to the content of the receipts.
    /// </summary>
    public DbSet<ReceiptEvent> ReceiptEvents => Set<ReceiptEvent>();

    /// <summary>
    /// Signatures printed on the issued receipts.
    /// </summary>
    public DbSet<ReceiptSignature> ReceiptSignatures => Set<ReceiptSignature>();

    /// <summary>
    /// Last receipt number given in each series.
    /// </summary>
    public DbSet<ReceiptNumberCounter> ReceiptNumberCounters => Set<ReceiptNumberCounter>();

    /// <summary>
    /// Types of food recognized by the app, which the price grid gives a price to.
    /// </summary>
    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();

    /// <summary>
    /// Price history of each catalog item, one row per effective date.
    /// </summary>
    public DbSet<Price> Prices => Set<Price>();

    /// <summary>
    /// Quality classes of donated food, with the percentage of the price kept for each one.
    /// </summary>
    public DbSet<QualityClass> QualityClasses => Set<QualityClass>();

    /// <summary>
    /// Confirmed matches between Business Central item codes and catalog items, reused on every import.
    /// </summary>
    public DbSet<BcItemMapping> BcItemMappings => Set<BcItemMapping>();

    /// <summary>
    /// History of every change made to a Business Central item mapping, with its author.
    /// </summary>
    public DbSet<BcItemMappingChange> BcItemMappingChanges => Set<BcItemMappingChange>();

    /// <summary>
    /// History of every change an administrator made to an employee's account, with the before and after values.
    /// </summary>
    public DbSet<UserAccountChange> UserAccountChanges => Set<UserAccountChange>();

    /// <summary>
    /// Names every table, column, key and index in snake_case.
    /// </summary>
    /// <param name="optionsBuilder">Builder used to configure the context.</param>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSnakeCaseNamingConvention();
    }

    /// <summary>
    /// Converts every date and time to UTC before it is written, so a value such as DateTimeOffset.Now can be saved.
    /// </summary>
    /// <param name="configurationBuilder">Builder used to configure the conventions of the model.</param>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
    }

    /// <summary>
    /// Applies every table configuration found in the Configurations folder, and adds the pg_trgm extension used by the donor search index.
    /// </summary>
    /// <param name="modelBuilder">Builder used to configure the model.</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MoissonDbContext).Assembly);
    }
}
