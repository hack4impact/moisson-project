using System.Net.Http.Headers;

using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Services;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Desktop;

/// <summary>
/// Runs the client of the desktop app against the real API and a real database, so the two cannot drift apart.
/// </summary>
[Trait("Category", "Integration")]
public class ApiClientEndpointTests(PermissionsApiFactory factory) : IClassFixture<PermissionsApiFactory>, IAsyncLifetime
{
    private static readonly string[] Roles = [RoleCodes.Philanthropy, RoleCodes.SupplyDirector, RoleCodes.Finance, RoleCodes.Admin, RoleCodes.ExecutiveDirector];

    public async Task InitializeAsync()
    {
        await using var context = factory.CreateDbContext();
        foreach (var role in Roles)
        {
            var email = Email(role);
            if (!await context.Users.AnyAsync(u => u.Email == email))
            {
                context.Users.Add(new User
                {
                    Email = email,
                    DisplayName = role,
                    EntraObjectId = Guid.Parse(ObjectId(role)),
                    RoleId = await context.Roles.Where(r => r.Code == role).Select(r => r.Id).SingleAsync(),
                });
            }
        }

        await context.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_donation_goes_from_its_entry_to_its_replacement()
    {
        var (philanthropy, director, finance, admin) = (Client(Roles[0]), Client(Roles[1]), Client(Roles[2]), Client(Roles[3]));
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-10);

        var name = "Ferme " + Guid.NewGuid().ToString("N")[..8];
        var donor = await philanthropy.CreateDonorAsync(new DonorRequest(name, "organization", "1, rue Test", "Montréal", "QC", "H2X 1Y4", null, null, null, null, null));
        Assert.Equal(DonorResultStatus.Success, donor.Status);
        var donorId = donor.Donor!.Id;
        Assert.Contains((await philanthropy.GetDonorsAsync(name, 1)).Page!.Items, d => d.Id == donorId);

        var code = Guid.NewGuid().ToString("N")[..10];
        var item = Ok(await admin.CreateCatalogItemAsync(new CatalogItemRequest("Pommes " + code, "Fruits frais", code, "KG", "B")));
        Ok(await admin.AddPriceAsync(item.Id, new PriceRequest(1.85m, day.AddDays(-30), "Liste annuelle")));
        Assert.Equal("Liste annuelle", Assert.Single(Ok(await philanthropy.GetPriceHistoryAsync(item.Id)).Prices).Source);
        Assert.Equal(["A", "B", "C"], Ok(await philanthropy.GetQualityClassesAsync()).Select(c => c.Code).Order());

        var refused = await philanthropy.CreateManualDonationAsync(new ManualDonationRequest(donorId, day, [new(item.Id, 10m, "B", 90m)]));
        Assert.Contains("entre 50 et 75", refused.ErrorMessage);
        var id = Ok(await philanthropy.CreateManualDonationAsync(new ManualDonationRequest(donorId, day, [new(item.Id, 10m, "B", 50m), new(item.Id, 4m, "A", 100m)]))).ReceiptId;

        var draft = Ok(await philanthropy.GetReceiptAsync(id));
        Assert.Equal(16.65m, draft.Summary.TotalAmount);
        draft = Ok(await philanthropy.UpdateReceiptLineAsync(id, draft.Lines.Single(l => l.QualityClass == "B").FoodItemId, new ReceiptLineRequest(20m, "B", 60m)));
        Assert.Equal(29.60m, draft.Summary.TotalAmount);
        draft = Ok(await philanthropy.RemoveReceiptLineAsync(id, draft.Lines.Single(l => l.QualityClass == "A").FoodItemId));
        Assert.Equal(22.20m, draft.Summary.TotalAmount);

        Ok(await philanthropy.ApplyReceiptActionAsync(id, ReceiptAction.Submit, null));
        var tooEarly = await finance.ApplyReceiptActionAsync(id, ReceiptAction.ApproveLevel1, null);
        Assert.False(tooEarly.IsSuccess);
        Assert.Contains(Ok(await director.GetReceiptsAsync(new ReceiptQuery(ToApprove: true), 1, 100)).Items, r => r.Id == id);
        Ok(await director.ApplyReceiptActionAsync(id, ReceiptAction.RefuseLevel1, "Poids à vérifier"));
        Assert.True(Ok(await philanthropy.GetReceiptAsync(id)).Summary.WasRefused);
        Ok(await philanthropy.ApplyReceiptActionAsync(id, ReceiptAction.Submit, null));
        Ok(await director.ApplyReceiptActionAsync(id, ReceiptAction.ApproveLevel1, null));
        Ok(await finance.ApplyReceiptActionAsync(id, ReceiptAction.ApproveLevel2, null));
        Ok(await Client(RoleCodes.ExecutiveDirector).ApplyReceiptActionAsync(id, ReceiptAction.ApproveLevel3, null));
        var number = Ok(await philanthropy.ApplyReceiptActionAsync(id, ReceiptAction.Issue, null)).ReceiptNumber;

        var pdf = Ok(await philanthropy.GetReceiptPdfAsync(id));
        Assert.EndsWith(".pdf", pdf.Name);
        Assert.Contains(number!, PdfText.Read(pdf.Content).All);
        var found = Assert.Single(Ok(await finance.GetReceiptsAsync(
            new ReceiptQuery(number, donorId, Statuses: [ReceiptStatus.Issued, ReceiptStatus.Approved]), 1, 25)).Items);
        Assert.Equal(id, found.Id);
        var export = Ok(await finance.ExportReceiptsAsync(new ReceiptQuery(number)));
        Assert.EndsWith(".csv", export.Name);
        Assert.Contains(number!, System.Text.Encoding.UTF8.GetString(export.Content));
        Assert.Equal((1, 1, 22.20m), Activity(Ok(await philanthropy.GetDonorActivityAsync(donorId))));
        Assert.True(Ok(await finance.GetDashboardAsync()).DonationCount >= 0);

        var replacement = Ok(await philanthropy.ReplaceReceiptAsync(id, "Mauvais poids"));
        var draft2 = Ok(await philanthropy.GetReceiptAsync(replacement.ReplacementReceiptId));
        Assert.Equal((ReceiptStatus.Draft, number), (draft2.Summary.Status, draft2.ReplacesReceiptNumber));
    }

    [Fact]
    public async Task A_donor_changed_by_someone_else_is_reported_as_such()
    {
        var philanthropy = Client(RoleCodes.Philanthropy);
        var request = new DonorRequest("Personne " + Guid.NewGuid().ToString("N")[..8], "individual", "1, rue Test", "Montréal", "QC", "H2X 1Y4", null, null, null, null, null);
        var donor = (await philanthropy.CreateDonorAsync(request)).Donor!;
        var change = request with { City = "Laval", Version = donor.Version };
        Assert.Equal(DonorResultStatus.Success, (await philanthropy.UpdateDonorAsync(donor.Id, change)).Status);

        Assert.Equal(DonorResultStatus.EditedMeanwhile, (await philanthropy.UpdateDonorAsync(donor.Id, change with { City = "Québec" })).Status);
    }

    [Fact]
    public async Task The_price_grid_is_managed_from_the_app()
    {
        var admin = Client(RoleCodes.Admin);
        var code = Guid.NewGuid().ToString("N")[..10];
        var withoutClass = await admin.CreateCatalogItemAsync(new CatalogItemRequest("Riz " + code, "Céréales", code, "KG", null));
        Assert.Equal("Choisissez une classe de qualité.", withoutClass.ErrorMessage);
        var item = Ok(await admin.CreateCatalogItemAsync(new CatalogItemRequest("Riz " + code, "Céréales", code, "KG", "B")));
        item = Ok(await admin.UpdateCatalogItemAsync(item.Id, new CatalogItemRequest("Riz brun " + code, "Céréales", code, "KG", "A")));
        Assert.StartsWith("Riz brun", item.Name);
        var price = Ok(await admin.AddPriceAsync(item.Id, new PriceRequest(2m, new DateOnly(2026, 1, 1), null)));
        var twice = await admin.AddPriceAsync(item.Id, new PriceRequest(3m, new DateOnly(2026, 1, 1), null));
        Assert.Contains("déjà un prix", twice.ErrorMessage);
        Assert.True((await admin.DeletePriceAsync(item.Id, price.Id)).IsSuccess);
        Assert.True((await admin.RemoveCatalogItemAsync(item.Id)).IsSuccess);
        Assert.DoesNotContain(Ok(await admin.GetCatalogItemsAsync()), i => i.Id == item.Id);

        Ok(await admin.UpdateQualityClassAsync("B", new QualityClassRequest(50m, 50m, 75m)));
        Assert.False((await admin.UpdateQualityClassAsync("A", new QualityClassRequest(90m, 90m, 90m))).IsSuccess);
        Assert.False((await Client(RoleCodes.Philanthropy).RemoveCatalogItemAsync(item.Id)).IsSuccess);
    }

    private static (int, int, decimal) Activity(DonorActivityDto activity) => (activity.DonationCount, activity.IssuedReceiptCount, activity.IssuedValue);

    private static T Ok<T>(ApiResult<T> result)
    {
        Assert.True(result.IsSuccess, $"{result.StatusCode}: {result.ErrorMessage}");
        return result.Value!;
    }

    private static string Email(string role) => $"{role.ToLowerInvariant()}.desktop@moissonmontreal.org";

    private static string ObjectId(string role) => $"eeeeeeee-0000-0000-0000-00000000000{Array.IndexOf(Roles, role)}";

    /// <summary>
    /// Creates the client of an employee, as the desktop app does.
    /// </summary>
    private ApiClient Client(string role)
    {
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.CreateToken(email: Email(role), objectId: ObjectId(role)));
        return new ApiClient(http);
    }
}
