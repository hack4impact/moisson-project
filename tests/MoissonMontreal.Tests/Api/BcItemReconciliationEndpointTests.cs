using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Catalog;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Tests.Fixtures;

using static MoissonMontreal.Tests.Fixtures.DonationExportFiles;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class BcItemReconciliationEndpointTests(PermissionsApiFactory factory) : IClassFixture<PermissionsApiFactory>, IAsyncLifetime
{
    private const string Route = "/api/bc-item-reconciliation";
    private const string PhilanthropyEmail = "philanthropy.reconciliation@moissonmontreal.org";
    private const string PhilanthropyObjectId = "dddddddd-0000-0000-0000-000000000001";
    private const string FinanceEmail = "finance.reconciliation@moissonmontreal.org";
    private const string FinanceObjectId = "dddddddd-0000-0000-0000-000000000002";

    private int _supplyUserId;

    public async Task InitializeAsync()
    {
        await using var context = factory.CreateDbContext();
        var existing = await context.Users.SingleOrDefaultAsync(u => u.Email == PhilanthropyEmail);
        if (existing is not null)
        {
            _supplyUserId = existing.Id;
            return;
        }

        var roles = await context.Roles.ToDictionaryAsync(r => r.Code, r => r.Id);
        var philanthropy = new User { Email = PhilanthropyEmail, DisplayName = "Sam Philanthropy", EntraObjectId = Guid.Parse(PhilanthropyObjectId), RoleId = roles[RoleCodes.Philanthropy] };
        context.Users.Add(philanthropy);
        context.Users.Add(new User { Email = FinanceEmail, DisplayName = "Fred Finance", EntraObjectId = Guid.Parse(FinanceObjectId), RoleId = roles[RoleCodes.Finance] });
        await context.SaveChangesAsync();
        _supplyUserId = philanthropy.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Unmatched_ListsTheCodesRejectedForLackOfAMapping_WithTheirLabelUnitAndRowCount()
    {
        var suffix = Suffix();
        var donorCode = await AddDonorAsync(suffix);
        var mapped = await AddMappedItemAsync($"Citron lime {suffix}", suffix);
        var pepper = $"BC-PEP-{suffix}";
        var tomato = $"BC-TOM-{suffix}";

        await ImportAsync(
            donorCode,
            $"COMA-{suffix}",
            Export(
                Line(pepper, "Poivron rouge", 10, "Bon"),
                Line(mapped, "Citron lime", 48, "Bon"),
                Line(tomato, "Tomate", 5, "Bon", unit: "CA"),
                Line(pepper, "Poivron rouge", 12, "Moyen")));

        var unmatched = await GetAsync<PagedResult<UnmatchedBcItemDto>>($"{Route}/unmatched?pageSize=100");

        var ours = unmatched.Items.Where(i => i.BusinessCentralCode.EndsWith(suffix)).ToList();
        Assert.Equal(
            [(pepper, "Poivron rouge", "KG", 2), (tomato, "Tomate", "CA", 1)],
            ours.Select(i => (i.BusinessCentralCode, i.Description, i.Unit, i.Rows)));
        Assert.Equal(unmatched.Items.Count, unmatched.TotalCount);
    }

    [Fact]
    public async Task Unmatched_LeavesOutACode_OnceAPersonConfirmsItsMapping()
    {
        var suffix = Suffix();
        var donorCode = await AddDonorAsync(suffix);
        var code = $"BC-BRO-{suffix}";
        await ImportAsync(donorCode, $"COMA-{suffix}", Export(Line(code, "Brocoli", 32, "Bon")));
        Assert.Contains(code, await UnmatchedCodesAsync());

        var catalogItemId = await AddCatalogItemAsync($"Brocoli {suffix}", $"CAT-{suffix}");
        using var client = Client(PhilanthropyEmail, PhilanthropyObjectId);
        var confirmed = await client.PostAsJsonAsync("/api/bc-item-mappings", new BcItemMappingCreateRequest(code, catalogItemId));
        Assert.Equal(HttpStatusCode.Created, confirmed.StatusCode);

        Assert.DoesNotContain(code, await UnmatchedCodesAsync());
    }

    [Fact]
    public async Task Suggestions_ProposeCatalogItemsWithTheirUnitAndCategory_WithoutSavingAMapping()
    {
        // Letters only: a digit of the suffix would count as a size of the item.
        var suffix = string.Concat(Suffix().Select(c => char.IsDigit(c) ? (char)(c - '0' + 'g') : c));
        var code = $"BC-MLK-{suffix}";
        var sameCode = await AddCatalogItemAsync($"Lait entier {suffix}", code);
        var otherSize = await AddCatalogItemAsync($"Lait {suffix} 4 L", $"CAT-{suffix}");

        var suggestions = await GetAsync<List<BcItemSuggestionDto>>(
            $"{Route}/suggestions?code={code}&description={Uri.EscapeDataString($"Lait {suffix} 1 L")}&unit=KG");

        Assert.Equal(sameCode, suggestions[0].CatalogItemId);
        Assert.Equal((BcItemSuggestionLevel.ExactCode, 100, "KG", "Produits laitiers"), (suggestions[0].Level, suggestions[0].Score, suggestions[0].Unit, suggestions[0].Category));
        var similar = Assert.Single(suggestions, s => s.CatalogItemId == otherSize);
        Assert.Equal((BcItemSuggestionLevel.SimilarName, true), (similar.Level, similar.SizeDiffers));
        Assert.True(similar.Score < 100);

        await using var context = factory.CreateDbContext();
        Assert.False(await context.BcItemMappings.AnyAsync(m => m.BusinessCentralCode == code));
    }

    [Fact]
    public async Task Suggestions_RequireACode()
    {
        using var client = Client(PhilanthropyEmail, PhilanthropyObjectId);

        var response = await client.GetAsync($"{Route}/suggestions?description=Lait");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("unmatched")]
    [InlineData("suggestions?code=1000112")]
    public async Task Endpoints_AreRefused_ForARoleThatCannotManageDonations(string path)
    {
        using var client = Client(FinanceEmail, FinanceObjectId);

        var response = await client.GetAsync($"{Route}/{path}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<List<string>> UnmatchedCodesAsync() =>
        (await GetAsync<PagedResult<UnmatchedBcItemDto>>($"{Route}/unmatched?pageSize=100")).Items.Select(i => i.BusinessCentralCode).ToList();

    private async Task<string> AddDonorAsync(string suffix)
    {
        await using var context = factory.CreateDbContext();
        var donor = new Donor { Name = "Ferme Bio", BusinessCentralCode = $"F-{suffix}" };
        context.Donors.Add(donor);
        await context.SaveChangesAsync();
        return donor.BusinessCentralCode!;
    }

    private async Task<Guid> AddCatalogItemAsync(string name, string code)
    {
        await using var context = factory.CreateDbContext();
        var item = new CatalogItem { Name = name, Category = "Produits laitiers", BusinessCentralCode = code, Unit = "KG" };
        context.CatalogItems.Add(item);
        await context.SaveChangesAsync();
        return item.Id;
    }

    private async Task<string> AddMappedItemAsync(string name, string suffix)
    {
        await using var context = factory.CreateDbContext();
        var item = new CatalogItem
        {
            Name = name,
            Category = "Fruits et légumes",
            BusinessCentralCode = $"BC-MAP-{suffix}",
            Unit = "KG",
            Prices = [new Price { UnitPrice = 12.50m, EffectiveDate = new DateOnly(2026, 11, 1) }],
        };
        context.CatalogItems.Add(item);
        context.BcItemMappings.Add(new BcItemMapping { BusinessCentralCode = item.BusinessCentralCode, CatalogItem = item, ConfirmedByUserId = _supplyUserId });
        await context.SaveChangesAsync();
        return item.BusinessCentralCode;
    }

    private async Task ImportAsync(string donorCode, string documentNumber, Stream file)
    {
        using var client = Client(PhilanthropyEmail, PhilanthropyObjectId);
        var content = new StreamContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        var form = new MultipartFormDataContent
        {
            { content, "file", "export.xlsx" },
            { new StringContent(donorCode), "donorCode" },
            { new StringContent(documentNumber), "documentNumber" },
            { new StringContent("2026-11-15"), "donationDate" },
        };

        var response = await client.PostAsync("/api/donation-imports", form);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<T> GetAsync<T>(string url)
    {
        using var client = Client(PhilanthropyEmail, PhilanthropyObjectId);
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private HttpClient Client(string email, string objectId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.CreateToken(email: email, objectId: objectId));
        return client;
    }

    private static string Suffix() => Guid.NewGuid().ToString("N")[..8];
}
