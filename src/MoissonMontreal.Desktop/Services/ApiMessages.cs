using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// Turns the messages of the API, written in English, into the French shown to the employees.
/// The tests check that every message the screens can receive has a translation.
/// </summary>
public static partial class ApiMessages
{
    /// <summary>
    /// Shown for a message without a translation, so no English text reaches the screen.
    /// </summary>
    public const string Unknown = "Le serveur a refusé la demande. Vérifiez les informations, puis réessayez.";

    /// <summary>
    /// French names of the fields.
    /// </summary>
    private static readonly Dictionary<string, string> Fields = new()
    {
        ["Name"] = "Le nom",
        ["Type"] = "Le type",
        ["Address"] = "L'adresse",
        ["City"] = "La ville",
        ["Province"] = "La province",
        ["PostalCode"] = "Le code postal",
        ["ContactPerson"] = "Le nom de la personne contact",
        ["Email"] = "Le courriel",
        ["Phone"] = "Le numéro de téléphone",
        ["Notes"] = "Le texte des notes",
        ["BusinessCentralCode"] = "Le code Business Central",
        ["Category"] = "La catégorie",
        ["Unit"] = "L'unité",
        ["Source"] = "La source",
        ["DonorId"] = "Le donateur",
        ["DonationDate"] = "La date du don",
        ["EffectiveDate"] = "La date d'entrée en vigueur",
        ["CatalogItemId"] = "L'article",
        ["DonationImportId"] = "L'import",
    };

    /// <summary>
    /// French names of the donor details a receipt needs.
    /// </summary>
    private static readonly Dictionary<string, string> DonorParts = new()
    {
        ["name"] = "nom",
        ["address"] = "adresse",
        ["city"] = "ville",
        ["province"] = "province",
        ["postal code"] = "code postal",
    };

    /// <summary>
    /// Patterns of the messages, with their French text. <c>$1</c> is the first value of the message.
    /// </summary>
    private static readonly (Regex Pattern, string French)[] Messages =
    [
        Rule("^This computer could not be connected", "Ce poste n'a pas pu se connecter à la base de données. Vérifiez votre connexion Internet, puis réessayez."),
        Rule("^This version of the application is too old", "Une nouvelle version de l'application est requise. Communiquez avec l'administration."),
        Rule("^The database is not updated", "La base de données n'est pas à jour pour cette version. Communiquez avec l'administration."),
        Rule("^The database cannot be reached", "La base de données ne répond pas. Vérifiez votre connexion Internet, puis réessayez."),
        Rule("^Type must be individual or organization", "Choisissez le type de donateur."),
        Rule("^Email must be a valid email address", "Entrez une adresse courriel complète, comme nom@exemple.org."),
        Rule("^The email must contain @", "Entrez une adresse courriel complète, comme nom@exemple.org."),
        Rule("^The name is required", "Le nom est obligatoire."),
        Rule("^Version is required", "Rechargez la fiche, puis réessayez."),
        Rule("^A donor with this Business Central code already exists", "Un autre donateur utilise déjà ce code Business Central."),
        Rule("^Another employee changed this donor", "Une autre personne a modifié ce donateur entre-temps. Rechargez la fiche, puis refaites vos changements."),
        Rule("^This donor does not exist", "Ce donateur n'existe plus."),
        Rule("^A catalog item with this Business Central code already exists", "Un article de la grille utilise déjà ce code Business Central."),
        Rule("^QualityClass must be one capital letter", "Choisissez une classe de qualité."),
        Rule("^QualityClass must be a quality class|^Quality class .* does not exist", "Choisissez une classe de qualité."),
        Rule("^UnitPrice must be greater than 0", "Entrez un prix plus grand que 0, avec au plus 4 décimales."),
        Rule("^This item already has a price that starts on this date", "Cet article a déjà un prix qui commence à cette date. Supprimez-le d'abord pour le corriger."),
        Rule("^The highest percentage cannot be below the lowest", "Le maximum ne peut pas être plus petit que le minimum."),
        Rule("^The default percentage must be between", "Le pourcentage par défaut doit être entre le minimum et le maximum."),
        Rule("^The percentage must be between 0 and 100", "Entrez un pourcentage de 0 à 100, avec au plus 2 décimales."),
        Rule("^The percentage of class (\\w) must be between ([\\d.]+) and ([\\d.]+)", "Le pourcentage de la classe $1 doit être entre $2 et $3."),
        Rule("^The percentage of class (\\w) never changes", "Le pourcentage de la classe $1 ne change jamais."),
        Rule("^Quantity must be greater than 0", "Entrez un poids plus grand que 0, avec au plus 2 décimales."),
        Rule("^DonationDate cannot be in the future", "La date du don ne peut pas être dans le futur."),
        Rule("^A donation must have between 1 and (\\d+)", "Un don doit avoir entre 1 et $1 articles."),
        Rule("^Choose an item of the price grid", "Choisissez un article de la grille de prix."),
        Rule("^This item has no price on the donation date", "Cet article n'a pas de prix à la date du don. Ajoutez son prix dans la grille."),
        Rule("^Prices are per kg, but this item is in (.+)\\.$", "Les prix sont au kilo, mais cet article est en $1."),
        Rule("^The total of the donation is too large", "Le total du don est trop élevé. Vérifiez les poids."),
        Rule("^This import has no food item left", "Il ne reste aucun article de cet import à mettre sur un reçu."),
        Rule("^A food item was put on another receipt", "Un article vient d'être mis sur un autre reçu. Réessayez."),
        Rule("^This food item is not on the receipt", "Cet article n'est plus sur le reçu. Rechargez la page."),
        Rule("only a draft can be changed", "Ce reçu n'est plus un brouillon : il ne peut plus être corrigé. Rechargez la page."),
        Rule("only an issued receipt can be cancelled and replaced", "Seul un reçu émis peut être annulé et remplacé. Rechargez la page."),
        Rule("was cancelled before it was issued", "Ce reçu a été annulé avant d'être émis : il n'a pas de PDF."),
        Rule("prepared or submitted a receipt cannot approve it", "Vous ne pouvez pas approuver un don que vous avez saisi, corrigé ou soumis. Une autre personne doit le faire."),
        Rule("^\\w+ is not allowed", "Le statut de ce reçu a changé entre-temps. Rechargez la page."),
        Rule("^A reason is required", "Entrez une raison."),
        Rule("^The reason must be (\\d+) characters", "La raison doit faire au plus $1 caractères."),
        Rule("^The receipt has no food item", "Le reçu n'a aucun article. Ajoutez les aliments donnés d'abord."),
        Rule("^A food item of the receipt has no (description|donation date)", "Un article du reçu est incomplet."),
        Rule("^The total of the receipt .* does not match", "Le total du reçu ne correspond pas à la somme de ses articles. Corrigez une ligne pour le recalculer."),
        Rule("^The advantage ", "L'avantage reçu doit être entre 0 $ et le total du reçu."),
        Rule("^Receipt .* does not exist", "Ce reçu n'existe pas."),
        Rule("^Import .* does not exist", "Cet import n'existe pas."),
        Rule("^Catalog item .* does not exist", "Cet article n'existe plus dans la grille de prix."),
        Rule("^Catalog item .* is no longer active", "Cet article a été retiré de la grille de prix."),
        Rule("^Business Central code (.+) already has a mapping", "Le code $1 est déjà associé à un article."),
        Rule("^Account .* was changed by someone else", "Une autre personne a modifié ce compte entre-temps. Rechargez la liste, puis réessayez."),
        Rule("^The email (.+) is already used", "Un autre compte utilise déjà le courriel $1."),
        Rule("is the last active administrator", "C'est le dernier compte d'administration actif : il doit garder son rôle et son accès."),
        Rule("^You cannot change your own role", "Vous ne pouvez pas changer votre propre rôle ni retirer votre propre accès."),
        Rule("^(Account|Role) .* does not exist", "Ce compte ou ce rôle n'existe plus. Rechargez la liste."),
        Rule("^Some of these lines were imported by someone else", "Ces lignes sont en train d'être importées par une autre personne. Attendez quelques secondes, puis réessayez."),
        Rule("^(No file was sent|The file is empty)", "Le fichier est vide. Exportez de nouveau les lignes du bon de commande depuis Business Central."),
        Rule("^The file is too large. The limit is (\\d+) MB", "Le fichier est trop gros : la limite est de $1 Mo."),
        Rule("^The file must be an Excel file", "Le fichier doit être un fichier Excel (.xlsx)."),
        Rule("^The file is not a valid Excel", "Le fichier n'est pas un fichier Excel valide. Exportez-le de nouveau depuis Business Central."),
        Rule("^The file does not have a sheet named", "Le fichier n'a pas de feuille « Lignes ». Vérifiez que c'est bien l'export des lignes du bon de commande."),
        Rule("sheet is missing these columns: (.+?)\\.?$", "Il manque des colonnes dans la feuille « Lignes » : $1."),
        Rule("has no donation line", "La feuille « Lignes » ne contient aucune ligne de don."),
        Rule("^The Business Central code of the donor is required|^The donor code must be", "Le code Business Central du donateur est obligatoire."),
        Rule("document number", "Le numéro du bon de commande est obligatoire, avec au plus 50 caractères."),
        Rule("^The donation date is required", "La date du don est obligatoire."),
        Rule("^(A text of the receipt|The text \")", "Un nom ou une adresse contient un caractère qui ne peut pas être imprimé. Corrigez la fiche du donateur ou le nom de l'article."),
        Rule("^The .+ is not configured", "Les renseignements officiels de l'organisme ne sont pas tous configurés sur le serveur. Communiquez avec l'administration."),
    ];

    /// <summary>
    /// Translates a message.
    /// </summary>
    /// <param name="message">Message sent by the API.</param>
    /// <returns>The French text, or <see cref="Unknown"/>.</returns>
    public static string ToFrench(string message)
    {
        if (IncompleteDonor().Match(message) is { Success: true } donor)
        {
            var parts = donor.Groups[1].Value.Split([", ", " and "], System.StringSplitOptions.None)
                .Select(part => DonorParts.GetValueOrDefault(part, part));
            return $"La fiche du donateur est incomplète ({string.Join(", ", parts)}). Complétez-la avant d'émettre le reçu.";
        }

        if (FieldRequired().Match(message) is { Success: true } required && Fields.TryGetValue(required.Groups[1].Value, out var missing))
        {
            return $"{missing} est obligatoire.";
        }

        if (FieldTooLong().Match(message) is { Success: true } tooLong && Fields.TryGetValue(tooLong.Groups[1].Value, out var field))
        {
            return $"{field} doit faire au plus {tooLong.Groups[2].Value} caractères.";
        }

        foreach (var (pattern, french) in Messages)
        {
            if (pattern.Match(message) is { Success: true } match)
            {
                return match.Result(french);
            }
        }

        return Unknown;
    }

    /// <summary>
    /// Builds a rule from a pattern.
    /// </summary>
    private static (Regex Pattern, string French) Rule(string pattern, string french) => (new Regex(pattern, RegexOptions.CultureInvariant), french);

    /// <summary>
    /// "Name is required."
    /// </summary>
    [GeneratedRegex(@"^(\w+) is required\.$")]
    private static partial Regex FieldRequired();

    /// <summary>
    /// "Name must be 200 characters or fewer." or "Name must be at most 200 characters."
    /// </summary>
    [GeneratedRegex(@"^(\w+) must be (?:at most )?(\d+) characters")]
    private static partial Regex FieldTooLong();

    /// <summary>
    /// "The donor profile is incomplete: the city and postal code are missing."
    /// </summary>
    [GeneratedRegex(@"^The donor profile is incomplete: the (.+?) (?:is|are) missing")]
    private static partial Regex IncompleteDonor();
}
