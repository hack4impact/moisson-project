using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Receipts;

public class ReceiptIssueCheckTests
{
    private static readonly ReceiptDonor CompleteDonor = new("Boulangerie Saint-Éloi", "4500, boulevard Saint-Laurent", "Montréal", "QC", "H2T 1R2");

    private static readonly ReceiptDocumentLine Bread = new("Pain", new DateOnly(2026, 11, 3), 12.50m, "kg", 4.00m, 75m, 37.50m);

    [Fact]
    public void CompleteReceipt_HasNoProblem()
    {
        Assert.Empty(ReceiptIssueCheck.FindProblems(TestReceiptIssuer.Create(), CompleteDonor, [Bread], 37.50m, 0m));
    }

    [Fact]
    public void IncompleteDonorAddress_IsRefused_WithTheMissingParts()
    {
        var donor = CompleteDonor with { Address = " ", PostalCode = null };

        var problems = ReceiptIssueCheck.FindProblems(TestReceiptIssuer.Create(), donor, [Bread], 37.50m, 0m);

        var problem = Assert.Single(problems);
        Assert.Contains("the street address and postal code are missing", problem);
        Assert.Contains("Complete the donor profile", problem);
    }

    [Fact]
    public void MissingOrganizationSetting_IsRefused_WithTheSettingToFill()
    {
        var issuer = TestReceiptIssuer.Create();
        issuer.RegistrationNumber = "";

        var problems = ReceiptIssueCheck.FindProblems(issuer, CompleteDonor, [Bread], 37.50m, 0m);

        Assert.Equal(["The charity registration number is not configured. Set ReceiptIssuer:RegistrationNumber in the API settings."], problems);
    }

    [Fact]
    public void AppraiserWithoutAddress_IsRefused()
    {
        var issuer = TestReceiptIssuer.Create();
        issuer.AppraiserName = "Évaluations Gagnon inc.";

        var problems = ReceiptIssueCheck.FindProblems(issuer, CompleteDonor, [Bread], 37.50m, 0m);

        Assert.Contains(problems, p => p.Contains("ReceiptIssuer:AppraiserAddress", StringComparison.Ordinal));
    }

    [Fact]
    public void ReceiptWithoutFoodItems_IsRefused()
    {
        var problems = ReceiptIssueCheck.FindProblems(TestReceiptIssuer.Create(), CompleteDonor, [], 0m, 0m);

        Assert.Contains(problems, p => p.StartsWith("The receipt has no food item", StringComparison.Ordinal));
    }

    [Fact]
    public void TotalThatDoesNotMatchTheLines_IsRefused()
    {
        var problems = ReceiptIssueCheck.FindProblems(TestReceiptIssuer.Create(), CompleteDonor, [Bread], 44.97m, 0m);

        Assert.Equal(
            ["The total of the receipt ($44.97) does not match the sum of its food items ($37.50). Recalculate the receipt before issuing it."],
            problems);
    }

    [Fact]
    public void AdvantageLargerThanTheTotal_IsRefused()
    {
        var problems = ReceiptIssueCheck.FindProblems(TestReceiptIssuer.Create(), CompleteDonor, [Bread], 37.50m, 40m);

        Assert.Contains(problems, p => p.StartsWith("The advantage ($40.00)", StringComparison.Ordinal));
    }
}
