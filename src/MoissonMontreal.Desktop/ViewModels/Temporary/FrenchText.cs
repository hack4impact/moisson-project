using System;
using System.Globalization;
using System.Linq;
using MoissonMontreal.Core.Catalog;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.ViewModels.Temporary;

/// <summary>
/// Puts the API's numbers, dates and error codes into French for the temporary donation screens.
/// Only formats and translates: every number shown comes from the API.
/// </summary>
public static class FrenchText
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("fr-CA");

    /// <summary>
    /// An amount in dollars with two decimals, such as 1 537,50 $.
    /// </summary>
    public static string Money(decimal amount) => amount.ToString("C2", Culture);

    /// <summary>
    /// A quantity or a percentage without useless decimals, such as 48 or 12,5.
    /// </summary>
    public static string Number(decimal value) => value.ToString("#,##0.####", Culture);

    public static string Percent(decimal value) => $"{Number(value)} %";

    public static string Date(DateOnly date) => date.ToString("d MMMM yyyy", Culture);

    public static string DateTime(DateTimeOffset moment) => moment.ToLocalTime().ToString("d MMMM yyyy 'à' HH:mm", Culture);

    public static string Status(DonationImportStatus status) => status switch
    {
        DonationImportStatus.Imported => "Import terminé : toutes les lignes ont été importées.",
        DonationImportStatus.ImportedWithErrors => "Import terminé avec des erreurs : les lignes valides ont été importées, les autres sont listées plus bas.",
        _ => "Rien n'a été importé : aucune ligne n'était valide. Corrigez les erreurs plus bas, puis importez de nouveau.",
    };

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

    /// <summary>
    /// Translates a reason given by the API for refusing a whole file. Unknown reasons are shown with the API's text.
    /// </summary>
    public static string FileProblem(string? detail, int? statusCode)
    {
        if (statusCode is null)
        {
            return "Le serveur est injoignable. Vérifiez votre connexion Internet, puis réessayez.";
        }

        if (statusCode == 403)
        {
            return "Votre rôle ne permet pas d'importer des dons.";
        }

        if (statusCode == 401)
        {
            return "Votre session a expiré. Déconnectez-vous, puis reconnectez-vous.";
        }

        var text = detail ?? string.Empty;
        return text switch
        {
            _ when text.StartsWith("No file was sent", StringComparison.Ordinal) => "Le fichier est vide. Exportez de nouveau les lignes du bon de commande depuis Business Central.",
            _ when text.StartsWith("The file is too large", StringComparison.Ordinal) => "Le fichier est trop gros : la limite est de 10 Mo.",
            _ when text.StartsWith("The file must be an Excel file", StringComparison.Ordinal) => "Le fichier doit être un fichier Excel (.xlsx).",
            _ when text.StartsWith("The file is not a valid Excel", StringComparison.Ordinal) => "Le fichier n'est pas un fichier Excel valide (.xlsx). Exportez-le de nouveau depuis Business Central.",
            _ when text.StartsWith("The file does not have a sheet named", StringComparison.Ordinal) => "Le fichier n'a pas de feuille « Lignes ». Vérifiez que c'est bien l'export des lignes du bon de commande.",
            _ when text.Contains("sheet is missing these columns", StringComparison.Ordinal) => $"Il manque des colonnes dans la feuille « Lignes » : {text[(text.IndexOf(':') + 1)..].Trim().TrimEnd('.')}.",
            _ when text.Contains("has no donation line", StringComparison.Ordinal) => "La feuille « Lignes » ne contient aucune ligne de don.",
            _ when text.Contains("donor", StringComparison.OrdinalIgnoreCase) && text.Contains("required", StringComparison.Ordinal) => "Le code Business Central du donateur est obligatoire.",
            _ when text.Contains("document number", StringComparison.OrdinalIgnoreCase) => "Le numéro du bon de commande (par exemple COMA-000295) est obligatoire et doit faire au plus 50 caractères.",
            _ when text.Contains("donation date", StringComparison.OrdinalIgnoreCase) => "La date du don est obligatoire.",
            _ when statusCode == 409 => "Ces lignes sont en train d'être importées par une autre personne. Attendez quelques secondes, puis réessayez.",
            _ => $"Le fichier n'a pas pu être importé. Détail technique : {text}",
        };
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
        DonationImportErrorCode.MissingQuality => "la qualité du test est vide. Valeurs acceptées : Bon, Moyen ou Mauvais.",
        DonationImportErrorCode.UnknownQuality => "la qualité du test n'est pas reconnue. Valeurs acceptées : Bon, Moyen ou Mauvais.",
        DonationImportErrorCode.UnknownDonor => "aucun donateur n'a ce code Business Central. Ajoutez le code au profil du donateur, puis importez de nouveau.",
        DonationImportErrorCode.UnmappedItem => "cet article n'est associé à aucun article de la grille de prix. Associez-le dans l'onglet « À associer », puis importez de nouveau.",
        DonationImportErrorCode.InactiveCatalogItem => "cet article est associé à un article retiré de la grille de prix. Revoyez son association.",
        DonationImportErrorCode.UnitMismatch => $"l'unité {error.Unit ?? "de la ligne"} ne correspond pas à l'unité du prix (kg). Cette ligne ne peut pas encore être évaluée.",
        DonationImportErrorCode.NoPriceOnDate => "aucun prix n'était en vigueur à la date du don pour cet article.",
        _ => error.Message,
    };
}
