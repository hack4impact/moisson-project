using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Tests.Fixtures;

using static MoissonMontreal.Tests.Fixtures.DonationExportFiles;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class DonationLinesEndpointTests(PermissionsApiFactory factory) : IClassFixture<PermissionsApiFactory>, IAsyncLifetime
{
    private const string Route = "/api/donation-lines";
    private const string PhilanthropyEmail = "philanthropy.lines@moissonmontreal.org";
    private const string PhilanthropyObjectId = "eeeeeeee-0000-0000-0000-000000000001";
    private const string FinanceEmail = "finance.lines@moissonmontreal.org";
    private const string FinanceObjectId = "eeeeeeee-0000-0000-0000-000000000002";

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
    public async Task List_ShowsEachLineOfAnImport_WithEveryNumberOfItsCalculation()
    {
        var data = await SeedAsync();
        var importId = await ImportAsync(
            data.DonorCodes[0],
            data.Suffix + "-1",
            Export(
                Line(data.LemonCode, "Citron lime", 48, "Bon"),
                Line(data.PepperCode, "Poivron", 100, "Moyen"),
                Line("INCONNU", "Article inconnu", 3, "Bon")));

        var page = await GetAsync<PagedResult<DonationLineDto>>($"{Route}?importId={importId}");

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(
            [
                ("Citron lime", "Citron lime " + data.Suffix, 48m, "KG", 12.50m, "A", 100m, 600.00m),
                ("Poivron", "Poivron " + data.Suffix, 100m, "KG", 18.75m, "B", 50m, 937.50m),
            ],
            page.Items
                .OrderBy(l => l.Name, StringComparer.Ordinal)
                .Select(l => (l.Name, l.CatalogItemName, l.Quantity, l.Unit, l.UnitPrice, l.QualityClass, l.QualityPercent, l.Value)));
        Assert.All(page.Items, l => Assert.Equal(("Ferme Bio " + data.Suffix, new DateOnly(2026, 11, 1)), (l.DonorName, l.PriceEffectiveDate)));
    }

    [Fact]
    public async Task List_FiltersByDonor_AndIsPaginated()
    {
        var data = await SeedAsync();
        await ImportAsync(data.DonorCodes[0], data.Suffix + "-1", Export(Line(data.LemonCode, "Citron lime", 48, "Bon"), Line(data.PepperCode, "Poivron", 100, "Moyen")));
        await ImportAsync(data.DonorCodes[1], data.Suffix + "-2", Export(Line(data.LemonCode, "Citron lime", 2, "Bon")));

        var firstPage = await GetAsync<PagedResult<DonationLineDto>>($"{Route}?donorId={data.DonorIds[0]}&pageSize=1");
        var otherDonor = await GetAsync<PagedResult<DonationLineDto>>($"{Route}?donorId={data.DonorIds[1]}");

        Assert.Equal((1, 2, 2), (firstPage.Items.Count, firstPage.TotalCount, firstPage.TotalPages));
        Assert.Equal(25.00m, Assert.Single(otherDonor.Items).Value);
    }

    [Fact]
    public async Task Totals_AddUpTheLinesPerDonor_AndInAll()
    {
        var data = await SeedAsync();
        await ImportAsync(data.DonorCodes[0], data.Suffix + "-1", Export(Line(data.LemonCode, "Citron lime", 48, "Bon"), Line(data.PepperCode, "Poivron", 100, "Moyen")));
        await ImportAsync(data.DonorCodes[1], data.Suffix + "-2", Export(Line(data.LemonCode, "Citron lime", 2, "Bon")));

        var totals = await GetAsync<DonationTotalsDto>($"{Route}/totals");
        var oneDonor = await GetAsync<DonationTotalsDto>($"{Route}/totals?donorId={data.DonorIds[0]}");

        Assert.Contains(new DonorTotalDto(data.DonorIds[0], "Ferme Bio " + data.Suffix, 2, 1537.50m), totals.Donors);
        Assert.Contains(new DonorTotalDto(data.DonorIds[1], "Marché Jean-Talon " + data.Suffix, 1, 25.00m), totals.Donors);
        Assert.Equal((totals.Donors.Sum(d => d.Total), totals.Donors.Sum(d => d.LineCount)), (totals.GrandTotal, totals.LineCount));
        Assert.Equal([new DonorTotalDto(data.DonorIds[0], "Ferme Bio " + data.Suffix, 2, 1537.50m)], oneDonor.Donors);
        Assert.Equal((2, 1537.50m), (oneDonor.LineCount, oneDonor.GrandTotal));
    }

    [Fact]
    public async Task List_RefusesAnInvalidPage()
    {
        using var client = Client(PhilanthropyEmail, PhilanthropyObjectId);

        var response = await client.GetAsync($"{Route}?pageSize=1000");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/totals")]
    public async Task Endpoints_AreRefused_ForARoleThatCannotManageDonations(string path)
    {
        using var client = Client(FinanceEmail, FinanceObjectId);

        var response = await client.GetAsync(Route + path);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<SeedData> SeedAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        await using var context = factory.CreateDbContext();
        var donors = new[]
        {
            new Donor { Name = "Ferme Bio " + suffix, BusinessCentralCode = $"F1-{suffix}" },
            new Donor { Name = "Marché Jean-Talon " + suffix, BusinessCentralCode = $"F2-{suffix}" },
        };
        context.Donors.AddRange(donors);
        var lemon = Item("Citron lime " + suffix, $"LEM-{suffix}", 12.50m);
        var pepper = Item("Poivron " + suffix, $"PEP-{suffix}", 18.75m);
        context.CatalogItems.AddRange(lemon, pepper);
        foreach (var item in new[] { lemon, pepper })
        {
            context.BcItemMappings.Add(new BcItemMapping { BusinessCentralCode = item.BusinessCentralCode, CatalogItem = item, ConfirmedByUserId = _supplyUserId });
        }

        await context.SaveChangesAsync();
        return new SeedData(suffix, [.. donors.Select(d => d.BusinessCentralCode!)], [.. donors.Select(d => d.Id)], lemon.BusinessCentralCode, pepper.BusinessCentralCode);
    }

    private static CatalogItem Item(string name, string code, decimal price) => new()
    {
        Name = name,
        Category = "Fruits et légumes",
        BusinessCentralCode = code,
        Unit = "KG",
        Prices = [new Price { UnitPrice = price, EffectiveDate = new DateOnly(2026, 11, 1) }],
    };

    private async Task<Guid> ImportAsync(string donorCode, string documentNumber, Stream file)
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
        return (await response.Content.ReadFromJsonAsync<DonationImportReport>())!.Import.Id;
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

    private sealed record SeedData(string Suffix, IReadOnlyList<string> DonorCodes, IReadOnlyList<Guid> DonorIds, string LemonCode, string PepperCode);
}
