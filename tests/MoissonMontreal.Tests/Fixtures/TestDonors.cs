using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Tests.Fixtures;

/// <summary>
/// Donors with everything a tax receipt needs.
/// </summary>
public static class TestDonors
{
    public static Donor Complete(string name = "Boulangerie Saint-Laurent") => new()
    {
        Name = name,
        Address = "4500, boulevard Saint-Laurent",
        City = "Montréal",
        Province = "QC",
        PostalCode = "H2T 1R2",
    };
}
