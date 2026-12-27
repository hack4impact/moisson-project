using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Column settings for the donors table.
/// </summary>
public class DonorConfiguration : IEntityTypeConfiguration<Donor>
{
    /// <summary>
    /// Name of the unique index on the Business Central code.
    /// </summary>
    public const string BusinessCentralCodeIndex = "ix_donors_business_central_code";

    /// <summary>
    /// Name of the trigram index on the search name, used by the donor search.
    /// </summary>
    public const string SearchNameIndex = "ix_donors_search_name";

    /// <summary>
    /// Configures the columns, the allowed types, the unique Business Central code and the search index.
    /// </summary>
    /// <param name="builder">Builder used to configure the donor entity.</param>
    public void Configure(EntityTypeBuilder<Donor> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_donors_name_not_empty", "length(name) > 0");
            t.HasCheckConstraint("ck_donors_type", $"type IN ('{DonorTypes.Individual}', '{DonorTypes.Organization}')");
            t.HasCheckConstraint("ck_donors_business_central_code_not_empty", "length(business_central_code) > 0");
        });

        builder.Property(d => d.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(d => d.Name).HasMaxLength(Donor.NameMaxLength);

        builder.Property(d => d.SearchName).HasMaxLength(Donor.NameMaxLength);

        builder.HasIndex(d => d.SearchName)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops")
            .HasDatabaseName(SearchNameIndex);

        builder.Property(d => d.IsActive).HasDefaultValue(true).HasSentinel(true);

        builder.Property(d => d.Type).HasMaxLength(20);

        builder.Property(d => d.City).HasMaxLength(Donor.CityMaxLength);

        builder.Property(d => d.Province).HasMaxLength(Donor.ProvinceMaxLength);

        builder.Property(d => d.PostalCode).HasMaxLength(Donor.PostalCodeMaxLength);

        builder.Property(d => d.ContactPerson).HasMaxLength(Donor.ContactPersonMaxLength);

        builder.Property(d => d.Email).HasMaxLength(Donor.EmailMaxLength);

        builder.Property(d => d.Phone).HasMaxLength(Donor.PhoneMaxLength);

        builder.Property(d => d.BusinessCentralCode).HasMaxLength(Donor.BusinessCentralCodeMaxLength);

        builder.HasIndex(d => d.BusinessCentralCode)
            .IsUnique()
            .HasDatabaseName(BusinessCentralCodeIndex);

        builder.Property(d => d.CreatedAt).HasDefaultValueSql("now()");

        // Mapped to the PostgreSQL system column xmin, which changes on every update, so no column is added.
        builder.Property(d => d.Version).IsRowVersion();
    }
}
