using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Design;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Tests.Desktop;

/// <summary>
/// Runs the screens of a donation against the data of the demonstration.
/// </summary>
public class ReceiptScreenTests
{
    private readonly FakeApiClient _api = new();
    private readonly NoFiles _files = new();

    [Fact]
    public async Task A_donation_goes_from_the_refusal_to_the_replacement()
    {
        var page = await OpenAsync(ReceiptStatus.PendingSupplyApproval);

        page.RefuseCommand.Execute(null);
        await page.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal("Entrez une raison.", page.PendingError);
        page.Reason = "Poids à vérifier";
        await page.ConfirmCommand.ExecuteAsync(null);
        Assert.False(page.IsConfirming);
        Assert.True(page.CanEditLines);

        await page.EditLineCommand.ExecuteAsync(page.Lines.First(l => l.Line.QualityClass == "B"));
        page.EditPercent = "90";
        await page.SaveLineCommand.ExecuteAsync(null);
        Assert.Contains("entre 50 et 75", page.EditError);
        page.EditPercent = "50";
        page.EditQuantity = "100,5";
        await page.SaveLineCommand.ExecuteAsync(null);
        Assert.False(page.IsEditing);
        Assert.Equal(page.Lines.Sum(l => l.Line.Value), page.Receipt!.Summary.TotalAmount);

        await page.SubmitCommand.ExecuteAsync(null);
        await page.ApproveCommand.ExecuteAsync(null);
        await page.ApproveCommand.ExecuteAsync(null);
        Assert.Equal("Troisième approbation : direction générale", page.StepText);
        await page.ApproveCommand.ExecuteAsync(null);
        page.IssueCommand.Execute(null);
        await page.ConfirmCommand.ExecuteAsync(null);
        var issued = page.Receipt!.Summary;
        Assert.Equal(ReceiptStatus.Issued, issued.Status);
        Assert.NotNull(issued.ReceiptNumber);
        Assert.False(page.CanEditLines);

        page.ReplaceCommand.Execute(null);
        page.Reason = "Mauvais donateur";
        await page.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal(ReceiptStatus.Draft, page.Receipt!.Summary.Status);
        Assert.Contains(issued.ReceiptNumber!, page.ReplacesText);
        Assert.Equal(ReceiptStatus.Cancelled, (await _api.GetReceiptAsync(issued.Id)).Value!.Summary.Status);
    }

    [Fact]
    public async Task The_reductions_explain_the_difference_with_the_full_value()
    {
        var page = await OpenAsync(ReceiptStatus.PendingSupplyApproval);
        var lost = page.Lines.Sum(l => l.FullAmount - l.Line.Value);
        Assert.Equal(page.Lines.Sum(l => l.FullAmount) - lost, page.Receipt!.Summary.TotalAmount);
        Assert.Equal(["B", "C"], page.Reductions.Select(r => r.Label.Split("classe ")[1][..1]));
    }

    [Fact]
    public async Task The_preview_follows_the_receipt()
    {
        var page = await OpenAsync(ReceiptStatus.Issued);
        var preview = new ReceiptViewModel(page, () => { });
        Assert.Null(preview.Watermark);
        page.CancelCommand.Execute(null);
        page.Reason = "Don en double";
        await page.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal("ANNULÉ", preview.Watermark);
        Assert.False(preview.ShowsSteps);
    }

    [Fact]
    public async Task A_manual_donation_names_the_line_to_fix_then_opens_its_receipt()
    {
        Guid? opened = null;
        var page = new ManualDonationViewModel(_api, id => opened = id);
        await page.LoadCommand.ExecuteAsync(null);
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Choisissez le donateur dans la liste.", page.ErrorMessage);

        page.DonorPicker.Selected = (await page.DonorPicker.Search("Entreprise", default)).First();
        var line = Assert.Single(page.Lines);
        line.Item = (await page.SearchItems("carottes", default)).First();
        Assert.Equal("A", line.QualityClass?.Class.Code);
        line.Quantity = "0";
        await page.SaveCommand.ExecuteAsync(null);
        Assert.StartsWith("Ligne 1 :", page.ErrorMessage);

        line.Quantity = "12,5";
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Null(page.ErrorMessage);
        Assert.Equal(20.00m, (await _api.GetReceiptAsync(opened!.Value)).Value!.Summary.TotalAmount);
    }

    [Fact]
    public async Task The_history_filters_together()
    {
        var main = DesignData.CreateMain(_files);
        var page = new HistoryViewModel(_api, main, _files);
        await page.LoadCommand.ExecuteAsync(null);
        var all = page.TotalCount;
        page.SelectedStatus = page.Statuses.First(s => s.Label == "Terminé");
        Assert.True(page.TotalCount < all);
        Assert.All(page.Results, r => Assert.Equal(ReceiptStatus.Issued, r.Receipt.Status));
        Assert.Single(page.Filters);
        page.ClearFiltersCommand.Execute(null);
        Assert.Equal(all, page.TotalCount);
        Assert.False(page.HasFilters);
    }

    [Theory]
    [InlineData(RoleCodes.Admin, true)]
    [InlineData(null, false)]
    public void Only_the_right_roles_change_the_prices(string? role, bool allowed) => Assert.Equal(allowed, new UserAccess(role).CanManagePrices);

    [Fact]
    public void Every_right_of_the_screens_follows_the_permissions_of_the_api()
    {
        foreach (var role in RoleCodes.All)
        {
            var access = new UserAccess(role);
            Assert.Equal(Permissions.AllowedRoles[Permissions.ManageDonations].Contains(role), access.CanManageDonations);
            Assert.Equal(Permissions.AllowedRoles[Permissions.ManageDonors].Contains(role), access.CanManageDonors);
            Assert.Equal(Permissions.AllowedRoles[Permissions.ExportData].Contains(role), access.CanExport);
            Assert.Equal(Permissions.AllowedRoles[Permissions.ManageAccounts].Contains(role), access.CanManageAccounts);
        }
    }

    [Fact]
    public void The_quality_classes_use_the_words_of_Business_Central() =>
        Assert.Equal(["Bon", "Moyen", "Mauvais"], new[] { "A", "B", "C" }.Select(ReceiptText.QualityClass));

    [Theory]
    [InlineData("12,5", 12.5)]
    [InlineData("12.5", 12.5)]
    [InlineData("1 250,75", 1250.75)]
    public void Numbers_are_read_with_a_comma_or_a_dot(string text, double expected)
    {
        Assert.True(DisplayText.TryReadNumber(text, out var number));
        Assert.Equal((decimal)expected, number);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData(null)]
    public void Other_texts_are_not_numbers(string? text) => Assert.False(DisplayText.TryReadNumber(text, out _));

    /// <summary>
    /// Opens the first receipt of the demonstration that has a status.
    /// </summary>
    private async Task<CalculationViewModel> OpenAsync(ReceiptStatus status)
    {
        var receipts = await _api.GetReceiptsAsync(new ReceiptQuery(Statuses: [status]), 1, 1);
        var page = new CalculationViewModel(_api, _files, receipts.Value!.Items[0].Id, () => { }, _ => { });
        await page.LoadCommand.ExecuteAsync(null);
        return page;
    }

    /// <summary>
    /// File dialogs that do nothing.
    /// </summary>
    private sealed class NoFiles : IFileService
    {
        public Task<string?> PickExcelFileAsync() => Task.FromResult<string?>(null);

        public Task<bool> SaveAsync(DownloadedFile file) => Task.FromResult(true);

        public Task OpenAsync(DownloadedFile file) => Task.CompletedTask;
    }
}
