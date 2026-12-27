using MoissonMontreal.Core.Donors;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Tests.Api;

public class DonorSearchTests
{
    [Theory]
    [InlineData("Hélène", "helene")]
    [InlineData("HÉLÈNE", "helene")]
    [InlineData("Jean Tremblay", "jean tremblay")]
    [InlineData("  Jean \t  Tremblay\n ", "jean tremblay")]
    [InlineData("École Saint-Jérôme", "ecole saint-jerome")]
    [InlineData("Ferme des Îles", "ferme des iles")]
    [InlineData("Garçon Noël Façade", "garcon noel facade")]
    [InlineData("O'Brien & Fils", "o'brien & fils")]
    [InlineData("100% Bio", "100% bio")]
    public void Normalize_RemovesAccents_LowersCase_AndKeepsOneSpaceBetweenWords(string text, string expected)
    {
        Assert.Equal(expected, DonorSearch.Normalize(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Normalize_ReturnsAnEmptyText_WhenThereIsNoWord(string? text)
    {
        Assert.Equal(string.Empty, DonorSearch.Normalize(text));
    }

    [Fact]
    public void Words_SplitsTheSearchIntoNormalizedWords()
    {
        Assert.Equal(["tremblay", "jean"], DonorSearch.Words("  TREMBLAY   Jéan "));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Words_ReturnsNoWord_WhenTheSearchIsEmpty(string? search)
    {
        Assert.Empty(DonorSearch.Words(search));
    }

    [Fact]
    public void Donor_SearchName_FollowsTheName()
    {
        var donor = new Donor { Name = "Hélène Tremblay" };
        Assert.Equal("helene tremblay", donor.SearchName);

        donor.Name = "Épicerie  du Plateau";

        Assert.Equal("epicerie du plateau", donor.SearchName);
    }

    [Fact]
    public void Donor_IsActive_ByDefault()
    {
        Assert.True(new Donor().IsActive);
    }
}
