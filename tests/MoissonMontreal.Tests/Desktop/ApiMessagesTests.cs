using MoissonMontreal.Core.Accounts;
using MoissonMontreal.Core.Catalog;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Tests.Desktop;

/// <summary>
/// Checks that the messages of the API reach the employees in French.
/// </summary>
public class ApiMessagesTests
{
    [Theory]
    [InlineData("Name is required.", "Le nom est obligatoire.")]
    [InlineData("PostalCode must be 20 characters or fewer.", "Le code postal doit faire au plus 20 caractères.")]
    [InlineData("The percentage of class B must be between 50 and 75, with at most 2 decimals.", "Le pourcentage de la classe B doit être entre 50 et 75.")]
    [InlineData("The donor profile is incomplete: the city and postal code are missing. Complete the donor profile before issuing the receipt.",
        "La fiche du donateur est incomplète (ville, code postal). Complétez-la avant d'émettre le reçu.")]
    [InlineData("The advantage ($5.00) must be between $0.00 and the total of the receipt.", "L'avantage reçu doit être entre 0 $ et le total du reçu.")]
    [InlineData("The Lignes sheet is missing these columns: Quantité, N°.", "Il manque des colonnes dans la feuille « Lignes » : Quantité, N°.")]
    public void Translates_with_the_values(string english, string french) => Assert.Equal(french, ApiMessages.ToFrench(english));

    [Theory]
    [InlineData("Type must be individual or organization.")]
    [InlineData("Email must be a valid email address, such as nom@exemple.org.")]
    [InlineData("The email must contain @ and be at most 254 characters.")]
    [InlineData("The name is required and must be at most 200 characters.")]
    [InlineData("Version is required: send the one received with the donor.")]
    [InlineData("A donor with this Business Central code already exists.")]
    [InlineData("Another employee changed this donor since you opened it. Reload it, then apply your changes again.")]
    [InlineData("This donor does not exist.")]
    [InlineData("A catalog item with this Business Central code already exists.")]
    [InlineData("QualityClass must be one capital letter, such as A, B or C.")]
    [InlineData("QualityClass must be a quality class that exists.")]
    [InlineData("UnitPrice must be greater than 0, with at most 4 decimals.")]
    [InlineData("EffectiveDate is required.")]
    [InlineData("Source must be 200 characters or fewer.")]
    [InlineData("This item already has a price that starts on this date. Delete it first to correct it.")]
    [InlineData("The highest percentage cannot be below the lowest.")]
    [InlineData("The default percentage must be between the lowest and the highest.")]
    [InlineData("The percentage must be between 0 and 100, with at most 2 decimals.")]
    [InlineData("The percentage of class A never changes.")]
    [InlineData("Quantity must be greater than 0, at most 1000000, with at most 2 decimals.")]
    [InlineData("DonationDate is required.")]
    [InlineData("DonationDate cannot be in the future.")]
    [InlineData("DonorId is required.")]
    [InlineData("A donation must have between 1 and 200 food items.")]
    [InlineData("Choose an item of the price grid.")]
    [InlineData("Prices are per kg, but this item is in CA.")]
    [InlineData("This item has no price on the donation date.")]
    [InlineData("The total of the donation is too large.")]
    [InlineData("A food item was put on another receipt in the meantime. Try again.")]
    [InlineData("This food item is not on the receipt.")]
    [InlineData("The receipt has no food item. Add the donated food before submitting the receipt.")]
    [InlineData("A reason is required for Cancel.")]
    [InlineData("The reason must be 500 characters or fewer.")]
    [InlineData("A food item of the receipt has no description.")]
    [InlineData("A food item of the receipt has no donation date.")]
    [InlineData("The total of the receipt ($5.00) does not match the sum of its food items ($4.00). Recalculate the receipt before issuing it.")]
    [InlineData("The legal name is not configured. Set ReceiptIssuer:LegalName in the API settings.")]
    [InlineData("The signature of the receipts is not configured. Add it with installer/update-database.ps1.")]
    [InlineData("The text \"abc\" cannot be printed. Correct the donor profile or the food item name before generating the receipt.")]
    [InlineData("No file was sent, or the file is empty. Send the Business Central export in a form field named file.")]
    [InlineData("The file is too large. The limit is 10 MB.")]
    [InlineData("The file must be an Excel file (.xlsx).")]
    [InlineData("The file is not a valid Excel (.xlsx) file.")]
    [InlineData("The file does not have a sheet named Lignes.")]
    [InlineData("The Lignes sheet has no donation line.")]
    [InlineData("The Business Central code of the donor is required.")]
    [InlineData("The donor code must be 20 characters or fewer.")]
    [InlineData("The Business Central document number, such as COMA-000295, is required.")]
    [InlineData("The document number must be 50 characters or fewer.")]
    [InlineData("The donation date is required, in the format yyyy-MM-dd.")]
    [InlineData("Some of these lines were imported by someone else at the same time. Nothing was saved: start the import again.")]
    [InlineData("This import has no food item left to put on a receipt: nothing was imported, or everything is already on a receipt.")]
    [InlineData("Import 7a0c does not exist.")]
    public void Every_message_of_the_screens_has_a_translation(string english) => Assert.NotEqual(ApiMessages.Unknown, ApiMessages.ToFrench(english));

    /// <summary>
    /// The messages of the exceptions are read from the exceptions, so a change of wording fails here.
    /// </summary>
    [Fact]
    public void The_messages_of_the_exceptions_have_a_translation()
    {
        var id = Guid.NewGuid();
        Exception[] exceptions =
        [
            new ReceiptNotFoundException(id),
            new ReceiptNeverIssuedException(id),
            new ReceiptNotReplaceableException(id, ReceiptStatus.Draft),
            new SubmitterCannotApproveException(id, ReceiptAction.ApproveLevel1),
            new InvalidReceiptTransitionException(ReceiptStatus.Issued, ReceiptAction.Submit, [ReceiptAction.Cancel]),
            new InvalidReceiptTransitionException(ReceiptStatus.Cancelled, ReceiptAction.Submit, []),
            new AccountNotFoundException(1),
            new LastActiveAdminException(1),
            new OwnAccountChangeException(1),
            new BcItemMappingConflictException("1000"),
            new CatalogItemInactiveException(id),
        ];
        Assert.All(exceptions, exception => Assert.NotEqual(ApiMessages.Unknown, ApiMessages.ToFrench(exception.Message)));
    }

    [Fact]
    public void An_unknown_message_never_shows_in_english() => Assert.Equal(ApiMessages.Unknown, ApiMessages.ToFrench("Something new happened."));
}
