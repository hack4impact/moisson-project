using System;
using System.Linq;
using MoissonMontreal.Core.Catalog;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.Models;

/// <summary>
/// French texts about the Business Central imports.
/// </summary>
public static class ImportText
{
    /// <summary>
    /// Sentence that tells the result of an import.
    /// </summary>
    public static string Status(DonationImportStatus status) => status switch
    {
        DonationImportStatus.Imported => "Import terminé : toutes les lignes ont été importées.",
        DonationImportStatus.ImportedWithErrors => "Import terminé avec des erreurs : les lignes valides ont été importées, les autres sont listées plus bas.",
        _ => "Rien n'a été importé : aucune ligne n'était valide. Corrigez les erreurs plus bas, puis importez de nouveau.",
    };

    /// <summary>
    /// How a catalog item was found, in a few words.
    /// </summary>
    public static string Level(BcItemSuggestionLevel level) => level switch
    {
        BcItemSuggestionLevel.ExactCode => "Même code",
        BcItemSuggestionLevel.SameName => "Même nom",
        _ => "Nom proche",
    };

    /// <summary>
    /// One rejected row, such as « Ligne 5 · 1000112 Poivron : … ».
    /// </summary>
    public static string ImportError(DonationImportErrorDto error)
    {
        var item = string.Join(' ', new[] { error.BusinessCentralCode, error.Description }.Where(text => !string.IsNullOrWhiteSpace(text)));
        var where = item.Length > 0 ? $"Ligne {error.RowNumber} · {item}" : $"Ligne {error.RowNumber}";
        return $"{where} : {ErrorMessage(error)}";
    }

private static string ErrorMessage(DonationImportErrorDto error) => error.Code switch
    {
        DonationImportErrorCode.ExcelError => "une cellule contient une erreur Excel (#N/A, #REF!, …). Corrigez-la dans Business Central, puis exportez de nouveau.",
        DonationImportErrorCode.NotAnItemLine => "cette ligne n'est pas un article (par exemple un commentaire). Elle n'est pas importée.",
        DonationImportErrorCode.MissingItemCode => "le numéro d'article (colonne N°) est vide.",
        DonationImportErrorCode.MissingQuantity => "la quantité est vide.",
        DonationImportErrorCode.InvalidQuantity => "la quantité n'est pas un nombre valide (au plus 2 décimales).",
        DonationImportErrorCode.NegativeQuantity => "la quantité est nulle ou négative, par exemple un retour. Un don doit avoir une quantité positive.",
        DonationImportErrorCode.MissingUnit => "l'unité de mesure est vide.",
        DonationImportErrorCode.MissingQuality => "la qualité est vide. Choisissez-en une dans « Lignes sans qualité dans le fichier », puis importez de nouveau.",
        DonationImportErrorCode.UnknownQuality => "la qualité du test n'est pas reconnue. Valeurs acceptées : Bon, Moyen ou Mauvais.",
        DonationImportErrorCode.UnknownDonor => "aucun donateur n'a ce code Business Central. Ajoutez le code au profil du donateur, puis importez de nouveau.",
        DonationImportErrorCode.UnmappedItem => "cet article n'est associé à aucun article de la grille de prix. Associez-le dans l'onglet « À associer », puis importez de nouveau.",
        DonationImportErrorCode.InactiveCatalogItem => "cet article est associé à un article retiré de la grille de prix. Revoyez son association.",
        DonationImportErrorCode.UnitMismatch when string.Equals(error.Unit, "KG", StringComparison.OrdinalIgnoreCase) =>
            "l'article associé dans la grille de prix n'est pas au kilo. Revoyez son association.",
        DonationImportErrorCode.UnitMismatch => $"la ligne est en {error.Unit ?? "une autre unité"} et son poids (colonne « Poids de la ligne ») est vide. Ajoutez le poids dans Business Central, puis exportez de nouveau.",
        DonationImportErrorCode.NoPriceOnDate => "aucun prix n'était en vigueur à la date du don pour cet article.",
        _ => error.Message,
    };
}
