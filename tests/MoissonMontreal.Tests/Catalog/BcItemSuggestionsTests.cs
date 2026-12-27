using MoissonMontreal.Core.Catalog;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Tests.Catalog;

public class BcItemSuggestionsTests
{
    [Fact]
    public void Suggest_FindsTheCatalogItemWithTheSameCode_First_WithAScoreOf100()
    {
        var sameCode = Item("Poivron vert", "1000112");

        var suggestion = Assert.Single(BcItemSuggestions.Suggest(" 1000112 ", "Tomate", "KG", [sameCode]));

        Assert.Equal((sameCode.Id, BcItemSuggestionLevel.ExactCode, 100), (suggestion.CatalogItemId, suggestion.Level, suggestion.Score));
    }

    [Fact]
    public void Suggest_FindsTheSameName_IgnoringCaseAccentsAndPunctuation()
    {
        var sameName = Item("citron lime bio");
        var noAccent = Item("PATES ALIMENTAIRES");

        var lime = Assert.Single(BcItemSuggestions.Suggest("1000094", "Citron-Lime  (Bio)", "KG", [sameName, noAccent]));
        var pasta = Assert.Single(BcItemSuggestions.Suggest("1000200", "Pâtes alimentaires", "KG", [sameName, noAccent]));

        Assert.Equal((sameName.Id, BcItemSuggestionLevel.SameName, 100), (lime.CatalogItemId, lime.Level, lime.Score));
        Assert.Equal((noAccent.Id, BcItemSuggestionLevel.SameName, 100), (pasta.CatalogItemId, pasta.Level, pasta.Score));
    }

    [Fact]
    public void Suggest_FindsASimilarName_WithItsTrigramScore()
    {
        var similar = Item("two words");

        var suggestion = Assert.Single(BcItemSuggestions.Suggest("1000300", "word", "KG", [similar]));

        Assert.Equal((BcItemSuggestionLevel.SimilarName, 36), (suggestion.Level, suggestion.Score));
    }

    [Fact]
    public void Similarity_GivesTheSameResultAsPostgresPgTrgm()
    {
        Assert.Equal(4.0 / 11, BcItemSuggestions.Similarity("word", "two words"), 6);
        Assert.Equal(1.0, BcItemSuggestions.Similarity("citron lime", "citron lime"), 6);
        Assert.Equal(0.0, BcItemSuggestions.Similarity("tomate", ""), 6);
    }

    [Fact]
    public void Suggest_GivesASimilarNameAtMost99_EvenWhenOnlyTheWordOrderDiffers()
    {
        var suggestion = Assert.Single(BcItemSuggestions.Suggest("1000094", "lime citron", "KG", [Item("Citron lime")]));

        Assert.Equal((BcItemSuggestionLevel.SimilarName, 99), (suggestion.Level, suggestion.Score));
    }

    [Fact]
    public void Suggest_LeavesOutNamesThatAreNotSimilarEnough()
    {
        Assert.Empty(BcItemSuggestions.Suggest("1000110", "Tomate", "KG", [Item("Brocoli"), Item("Pomme de terre")]));
    }

    [Fact]
    public void Suggest_KeepsAtMostFiveItems_SurestFirst()
    {
        var exactCode = Item("Autre nom", "1000500");
        var sameName = Item("Pomme rouge");
        var similar = new[] { Item("Pomme rouge gala"), Item("Pommes rouges"), Item("Pomme rouge bio extra"), Item("Pomme jaune"), Item("Pomme") };

        var suggestions = BcItemSuggestions.Suggest("1000500", "Pomme rouge", "KG", [.. similar, sameName, exactCode]);

        Assert.Equal(BcItemSuggestions.MaxSuggestions, suggestions.Count);
        Assert.Equal(exactCode.Id, suggestions[0].CatalogItemId);
        Assert.Equal(sameName.Id, suggestions[1].CatalogItemId);
        Assert.All(suggestions.Skip(2), s => Assert.Equal(BcItemSuggestionLevel.SimilarName, s.Level));
        Assert.Equal(suggestions.Skip(2).Select(s => s.Score).OrderDescending(), suggestions.Skip(2).Select(s => s.Score));
    }

    [Fact]
    public void Suggest_ShowsAnItemOnce_AtItsSurestLevel()
    {
        var item = Item("Poivron", "1000112");

        var suggestion = Assert.Single(BcItemSuggestions.Suggest("1000112", "Poivron", "KG", [item]));

        Assert.Equal(BcItemSuggestionLevel.ExactCode, suggestion.Level);
    }

    [Fact]
    public void Suggest_IgnoresInactiveCatalogItems()
    {
        var removed = Item("Poivron", "1000112");
        removed.IsActive = false;

        Assert.Empty(BcItemSuggestions.Suggest("1000112", "Poivron", "KG", [removed]));
    }

    [Fact]
    public void Suggest_FlagsANearlyIdenticalNameWithAnotherSize_AndNeverScoresItAsSure()
    {
        var fourLitres = Item("Lait 4 L");
        var oneLitre = Item("Lait 1 L");

        var suggestions = BcItemSuggestions.Suggest("1000600", "Lait 1 L", "KG", [fourLitres, oneLitre]);

        Assert.Equal(
            [(oneLitre.Id, BcItemSuggestionLevel.SameName, 100, false), (fourLitres.Id, BcItemSuggestionLevel.SimilarName, 60, true)],
            suggestions.Select(s => (s.CatalogItemId, s.Level, s.Score, s.SizeDiffers)));
    }

    [Fact]
    public void Suggest_FlagsACatalogItemPricedInAnotherUnit_AndShowsItsUnitAndCategory()
    {
        var suggestion = Assert.Single(BcItemSuggestions.Suggest("1000094", "Citron lime", "CA", [Item("Citron lime")]));

        Assert.Equal((true, "KG", "Fruits et légumes"), (suggestion.UnitDiffers, suggestion.Unit, suggestion.Category));
    }

    [Fact]
    public void Suggest_OnlyComparesCodes_WhenTheDescriptionIsUnknown()
    {
        var sameCode = Item("Poivron", "1000112");

        var suggestion = Assert.Single(BcItemSuggestions.Suggest("1000112", null, null, [sameCode, Item("Poivron")]));

        Assert.Equal((sameCode.Id, false, false), (suggestion.CatalogItemId, suggestion.UnitDiffers, suggestion.SizeDiffers));
    }

    [Fact]
    public void Normalize_RemovesCaseAccentsPunctuationAndExtraSpaces()
    {
        Assert.Equal("citron lime bio", BcItemSuggestions.Normalize("  Citron-Lime  (Bio) "));
        Assert.Equal("pates 1 5 kg", BcItemSuggestions.Normalize("PÂTES 1,5 kg"));
    }

    private static CatalogItem Item(string name, string? code = null) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Category = "Fruits et légumes",
        BusinessCentralCode = code ?? $"CAT-{Guid.NewGuid():N}"[..12],
        Unit = "KG",
        IsActive = true,
    };
}
