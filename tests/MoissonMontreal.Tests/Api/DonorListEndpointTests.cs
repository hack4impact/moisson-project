using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoissonMontreal.Api.Controllers;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class DonorListEndpointTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    [Fact]
    public async Task List_ReturnsUnauthorized_WhenTokenIsMissing()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/donors");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RoleCodes.Philanthropy)]
    [InlineData(RoleCodes.SupplyDirector)]
    [InlineData(RoleCodes.Finance)]
    [InlineData(RoleCodes.ExecutiveDirector)]
    [InlineData(RoleCodes.Admin)]
    public async Task List_ReturnsOk_ForEveryRole(string role)
    {
        await SeedAsync(Donor("Boulangerie Saint-Laurent"));
        using var client = await CreateClientAsync(role);

        var page = await ListAsync(client, "");

        Assert.Equal(["Boulangerie Saint-Laurent"], page.Items.Select(d => d.Name));
    }

    [Fact]
    public async Task List_ReturnsTheFirstPage_SortedByName_WithTheTotals()
    {
        await SeedAsync(Enumerable.Range(1, 30).Select(n => Donor($"Donateur {n:D2}")).Reverse().ToArray());
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, "");

        Assert.Equal(Enumerable.Range(1, 25).Select(n => $"Donateur {n:D2}"), page.Items.Select(d => d.Name));
        Assert.Equal(1, page.Page);
        Assert.Equal(DonorsController.DefaultPageSize, page.PageSize);
        Assert.Equal(30, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
    }

    [Fact]
    public async Task List_ReturnsTheRequestedPage()
    {
        await SeedAsync(Enumerable.Range(1, 30).Select(n => Donor($"Donateur {n:D2}")).ToArray());
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, "?page=2&pageSize=25");

        Assert.Equal(Enumerable.Range(26, 5).Select(n => $"Donateur {n:D2}"), page.Items.Select(d => d.Name));
        Assert.Equal(2, page.Page);
        Assert.Equal(30, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
    }

    [Fact]
    public async Task List_CapsThePageSizeAt100()
    {
        await SeedAsync(Enumerable.Range(1, 105).Select(n => Donor($"Donateur {n:D3}")).ToArray());
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, "?pageSize=500");

        Assert.Equal(DonorsController.MaxPageSize, page.PageSize);
        Assert.Equal(100, page.Items.Count);
        Assert.Equal(105, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public async Task List_ReturnsAnEmptyPageWithTheTotals_WhenThePageIsPastTheEnd(int pageNumber)
    {
        await SeedAsync(Enumerable.Range(1, 30).Select(n => Donor($"Donateur {n:D2}")).ToArray());
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, $"?page={pageNumber}");

        Assert.Empty(page.Items);
        Assert.Equal(pageNumber, page.Page);
        Assert.Equal(30, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
    }

    [Fact]
    public async Task List_ReturnsNoPages_WhenThereIsNoDonor()
    {
        await SeedAsync();
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, "");

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
        Assert.Equal(0, page.TotalPages);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("-name")]
    [InlineData("createdAt")]
    [InlineData("-createdAt")]
    public async Task List_NeverRepeatsOrSkipsADonor_AcrossPages_EvenWithTheSameNameAndDate(string sort)
    {
        var sameMoment = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        var donors = Enumerable.Range(1, 23)
            .Select(n => Donor(n % 3 == 0 ? $"Donateur {n:D2}" : "Même nom", createdAt: sameMoment))
            .ToArray();
        await SeedAsync(donors);
        using var client = await CreateClientAsync();

        var seen = new List<Guid>();
        for (var pageNumber = 1; pageNumber <= 6; pageNumber++)
        {
            var page = await ListAsync(client, $"?page={pageNumber}&pageSize=4&sort={sort}");
            seen.AddRange(page.Items.Select(d => d.Id));
        }

        Assert.Equal(23, seen.Count);
        Assert.Equal(donors.Select(d => d.Id).Order(), seen.Order());
    }

    [Fact]
    public async Task List_SortsByNameDescending_OrByDateAdded()
    {
        await SeedAsync(
            Donor("Boulangerie", createdAt: new DateTimeOffset(2026, 11, 3, 0, 0, 0, TimeSpan.Zero)),
            Donor("Alimentation", createdAt: new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero)),
            Donor("Charcuterie", createdAt: new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero)));
        using var client = await CreateClientAsync();

        Assert.Equal(["Charcuterie", "Boulangerie", "Alimentation"], (await ListAsync(client, "?sort=-name")).Items.Select(d => d.Name));
        Assert.Equal(["Charcuterie", "Alimentation", "Boulangerie"], (await ListAsync(client, "?sort=createdAt")).Items.Select(d => d.Name));
        Assert.Equal(["Boulangerie", "Alimentation", "Charcuterie"], (await ListAsync(client, "?sort=-createdAt")).Items.Select(d => d.Name));
    }

    [Fact]
    public async Task List_LeavesOutDeactivatedDonors_UnlessAskedFor()
    {
        await SeedAsync(Donor("Actif"), Donor("Désactivé", isActive: false));
        using var client = await CreateClientAsync();

        var byDefault = await ListAsync(client, "");
        var withInactive = await ListAsync(client, "?includeInactive=true");

        Assert.Equal(["Actif"], byDefault.Items.Select(d => d.Name));
        Assert.Equal(1, byDefault.TotalCount);
        Assert.Equal(["Actif", "Désactivé"], withInactive.Items.Select(d => d.Name));
        Assert.Equal([true, false], withInactive.Items.Select(d => d.IsActive));
        Assert.Equal(2, withInactive.TotalCount);
    }

    [Theory]
    [InlineData("helene")]
    [InlineData("HELENE")]
    [InlineData("Hélène")]
    [InlineData("lene")]
    [InlineData("  roy   helene ")]
    public async Task List_FindsTheName_WithoutRegardToCaseAccentsSpacesOrOrder(string search)
    {
        await SeedAsync(Donor("Hélène Roy"), Donor("Marie Tremblay"));
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, $"?q={Uri.EscapeDataString(search)}");

        Assert.Equal(["Hélène Roy"], page.Items.Select(d => d.Name));
        Assert.Equal(1, page.TotalCount);
    }

    [Fact]
    public async Task List_FindsJeanTremblay_WhenSearchingTremblayJean_AndRequiresEveryWord()
    {
        await SeedAsync(Donor("Jean Tremblay"), Donor("Jean Roy"), Donor("Marie Tremblay"), Donor("Épicerie Tremblay et Jean"));
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, "?q=tremblay%20jean");

        Assert.Equal(["Épicerie Tremblay et Jean", "Jean Tremblay"], page.Items.Select(d => d.Name));
    }

    [Fact]
    public async Task List_SearchesOrganizationsAndIndividuals()
    {
        await SeedAsync(Donor("Boulangerie Saint-Laurent"), Donor("Jean Tremblay", type: DonorTypes.Individual));
        using var client = await CreateClientAsync();

        Assert.Equal(["Boulangerie Saint-Laurent"], (await ListAsync(client, "?q=saint-laurent")).Items.Select(d => d.Name));
        Assert.Equal(["Jean Tremblay"], (await ListAsync(client, "?q=tremblay")).Items.Select(d => d.Name));
    }

    [Theory]
    [InlineData("%", "100% Bio")]
    [InlineData("_", "Ferme_Nord")]
    [InlineData("'", "O'Brien & Fils")]
    [InlineData("o'brien", "O'Brien & Fils")]
    [InlineData("\\", "Coop \\ Sud")]
    [InlineData("100%", "100% Bio")]
    public async Task List_MatchesSpecialCharactersLiterally_InsteadOfReturningEveryDonor(string search, string expected)
    {
        await SeedAsync(Donor("100% Bio"), Donor("Ferme_Nord"), Donor("O'Brien & Fils"), Donor("Coop \\ Sud"), Donor("Marie Tremblay"));
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, $"?q={Uri.EscapeDataString(search)}");

        Assert.Equal([expected], page.Items.Select(d => d.Name));
    }

    [Theory]
    [InlineData("%%")]
    [InlineData("'; DROP TABLE donors; --")]
    [InlineData("a_b")]
    public async Task List_ReturnsNoDonor_WhenTheSpecialCharactersMatchNoName(string search)
    {
        await SeedAsync(Donor("Marie Tremblay"), Donor("Jean Roy"));
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, $"?q={Uri.EscapeDataString(search)}");

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
        Assert.Equal(2, (await ListAsync(client, "")).TotalCount);
    }

    [Fact]
    public async Task List_ReturnsEveryDonor_WhenTheSearchIsBlank()
    {
        await SeedAsync(Donor("Marie Tremblay"), Donor("Jean Roy"));
        using var client = await CreateClientAsync();

        var page = await ListAsync(client, "?q=%20%20");

        Assert.Equal(2, page.TotalCount);
    }

    [Theory]
    [InlineData("?page=0", "page", "page must be 1 or more.")]
    [InlineData("?page=-1", "page", "page must be 1 or more.")]
    [InlineData("?pageSize=0", "pageSize", "pageSize must be 1 or more.")]
    [InlineData("?sort=city", "sort", "sort must be one of: name, -name, createdAt, -createdAt.")]
    [InlineData("?sort=NAME", "sort", "sort must be one of: name, -name, createdAt, -createdAt.")]
    public async Task List_ReturnsBadRequest_WithOneMessage_WhenAParameterIsInvalid(string query, string field, string message)
    {
        using var client = await CreateClientAsync();

        var response = await client.GetAsync($"/api/donors{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([field], problem!.Errors.Keys);
        Assert.Equal([message], problem.Errors[field]);
    }

    [Fact]
    public async Task List_ReturnsOnlyTheListFields()
    {
        await SeedAsync(Donor("Boulangerie Saint-Laurent"));
        using var client = await CreateClientAsync();

        using var json = JsonDocument.Parse(await client.GetStringAsync("/api/donors"));

        Assert.Equal(
            ["items", "page", "pageSize", "totalCount", "totalPages"],
            json.RootElement.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(
            ["address", "businessCentralCode", "city", "contactPerson", "email", "id", "isActive", "name", "phone", "type"],
            json.RootElement.GetProperty("items")[0].EnumerateObject().Select(p => p.Name).Order());
    }

    private async Task SeedAsync(params Donor[] donors)
    {
        await using var context = new MoissonDbContext(
            new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(factory.OwnerConnectionString).Options);
        await context.Donors.ExecuteDeleteAsync();
        context.Donors.AddRange(donors);
        await context.SaveChangesAsync();
    }

    private static Donor Donor(
        string name,
        string type = DonorTypes.Organization,
        bool isActive = true,
        DateTimeOffset? createdAt = null) => new()
    {
        Name = name,
        Type = type,
        City = "Montréal",
        IsActive = isActive,
        CreatedAt = createdAt ?? default,
    };

    private async Task<HttpClient> CreateClientAsync(string role = RoleCodes.Admin)
    {
        await factory.SignInAsAsync(role);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.CreateToken());
        return client;
    }

    private static async Task<PagedResult<DonorSummaryDto>> ListAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/donors{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<DonorSummaryDto>>())!;
    }
}
