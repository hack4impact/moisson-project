using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Tests.Fixtures;

using static MoissonMontreal.Tests.Fixtures.DonationExportFiles;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class DonationImportEndpointTests(PermissionsApiFactory factory) : IClassFixture<PermissionsApiFactory>, IAsyncLifetime
{
    private const string Route = "/api/donation-imports";
    private const string PhilanthropyEmail = "philanthropy.import@moissonmontreal.org";
    private const string PhilanthropyObjectId = "cccccccc-0000-0000-0000-000000000001";
    private const string FinanceEmail = "finance.import@moissonmontreal.org";
    private const string FinanceObjectId = "cccccccc-0000-0000-0000-000000000002";

    private static readonly DateOnly DonationDate = new(2026, 11, 15);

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

        var philanthropy = NewUser(PhilanthropyEmail, "Sam Philanthropy", PhilanthropyObjectId, await RoleIdAsync(context, RoleCodes.Philanthropy));
        context.Users.Add(philanthropy);
        context.Users.Add(NewUser(FinanceEmail, "Fred Finance", FinanceObjectId, await RoleIdAsync(context, RoleCodes.Finance)));
        await context.SaveChangesAsync();
        _supplyUserId = philanthropy.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Import_ValuesEachLineAsCheckedByHand_AndFreezesThePriceAndPercentage()
    {
        var scenario = await SeedAsync(
            ("Citron lime", 12.50m),
            ("Poivron", 18.75m),
            ("Tomate", 9.99m),
            ("Brocoli", 14.333m),
            ("Fruits et Légumes variés", 7.1235m),
            ("Pomme", 0.45m),
            ("Laitue", 3.00m));
        using var file = Export(
            Line(scenario.Code(0), "Citron lime", 48, "Bon"),
            Line(scenario.Code(1), "Poivron", 100, "Moyen"),
            Line(scenario.Code(2), "Tomate", 56, "Bon"),
            Line(scenario.Code(3), "Brocoli", 32, "Moyen"),
            Line(scenario.Code(4), "Fruits et Légumes variés", 46, "Bon"),
            Line(scenario.Code(5), "Pomme", 1, "Moyen"),
            Line(scenario.Code(6), "Laitue", 20, "Mauvais"));

        var response = await ImportAsync(file, scenario);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<DonationImportReport>();
        Assert.NotNull(report);
        Assert.Equal(
            (DonationImportStatus.Imported, 7, 7, 0, 0, 2654.18m),
            (report.Import.Status, report.Import.RowsRead, report.Import.RowsImported, report.Import.RowsRejected, report.Import.RowsAlreadyImported, report.Import.TotalValue));

        var lines = await GetAsync<PagedResult<DonationImportLineDto>>($"{Route}/{report.Import.Id}/lines?pageSize=100");
        Assert.Equal(
            new[]
            {
                (scenario.Code(0), 48m, "A", 100m, 12.50m, 600.00m),
                (scenario.Code(1), 100m, "B", 50m, 18.75m, 937.50m),
                (scenario.Code(2), 56m, "A", 100m, 9.99m, 559.44m),
                (scenario.Code(3), 32m, "B", 50m, 14.333m, 229.33m),
                (scenario.Code(4), 46m, "A", 100m, 7.1235m, 327.68m),
                (scenario.Code(5), 1m, "B", 50m, 0.45m, 0.23m),
                (scenario.Code(6), 20m, "C", 0m, 3.00m, 0.00m),
            }.OrderBy(l => l.Item1, StringComparer.Ordinal),
            lines.Items
                .OrderBy(l => l.BusinessCentralCode, StringComparer.Ordinal)
                .Select(l => (l.BusinessCentralCode!, l.Quantity, l.QualityClass, l.QualityPercent!.Value, l.UnitPrice!.Value, l.Value!.Value)));
        Assert.All(lines.Items, l => Assert.Equal(new DateOnly(2026, 11, 1), l.PriceEffectiveDate));
    }

    [Fact]
    public async Task Import_UsesThePriceInEffectOnTheDonationDate()
    {
        var scenario = await SeedAsync(("Poivron", 10.00m));
        await AddPriceAsync(scenario.CatalogItemIds[0], 99.00m, new DateOnly(2026, 12, 1));

        var report = await ImportReportAsync(Export(Line(scenario.Code(0), "Poivron", 10, "Bon")), scenario);

        Assert.Equal(100.00m, report.Import.TotalValue);
    }

    [Fact]
    public async Task Import_KeepsTheFrozenValue_WhenThePriceGridChangesLater()
    {
        var scenario = await SeedAsync(("Tomate", 9.99m));
        var report = await ImportReportAsync(Export(Line(scenario.Code(0), "Tomate", 56, "Bon")), scenario);

        await using (var context = factory.CreateDbContext())
        {
            await context.Prices
                .Where(p => p.CatalogItemId == scenario.CatalogItemIds[0])
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.UnitPrice, 50.00m));
        }

        var line = Assert.Single((await GetAsync<PagedResult<DonationImportLineDto>>($"{Route}/{report.Import.Id}/lines")).Items);
        Assert.Equal((9.99m, 559.44m), (line.UnitPrice, line.Value));
    }

    [Fact]
    public async Task Import_RejectsTheInvalidRows_WithTheirRowNumberAndReason_AndImportsTheOthers()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m), ("Brocoli", 14.00m), ("Kiwi", 5.00m), ("Ancien", 4.00m));
        await SetUnitAsync(scenario.CatalogItemIds[1], "CA");
        await AddPriceAsync(scenario.CatalogItemIds[2], 5.00m, new DateOnly(2026, 12, 1), replace: true);
        await DeactivateAsync(scenario.CatalogItemIds[3]);
        var unmapped = "UNMAPPED-" + Guid.NewGuid().ToString("N")[..8];
        using var file = Export(
            Line(scenario.Code(0), "Citron lime", 48, "Bon"),
            Line(unmapped, "Mangue", 10, "Bon"),
            Line(scenario.Code(1), "Brocoli", 32, "Bon"),
            Line(scenario.Code(2), "Kiwi", 5, "Bon"),
            Line(scenario.Code(3), "Ancien", 5, "Bon"),
            Line(scenario.Code(0), "Citron lime", "", "Bon"),
            ["Commentaire", "", "", "Livraison en retard", "", "", "", ""]);

        var report = await ImportReportAsync(file, scenario);

        Assert.Equal(
            (DonationImportStatus.ImportedWithErrors, 7, 1, 6, 600.00m),
            (report.Import.Status, report.Import.RowsRead, report.Import.RowsImported, report.Import.RowsRejected, report.Import.TotalValue));
        Assert.Equal([unmapped], report.UnmappedItems);
        Assert.Empty(report.UnknownDonors);
        var errors = await GetAsync<PagedResult<DonationImportErrorDto>>($"{Route}/{report.Import.Id}/errors");
        Assert.Equal(
            [
                (3, DonationImportErrorCode.UnmappedItem),
                (4, DonationImportErrorCode.UnitMismatch),
                (5, DonationImportErrorCode.NoPriceOnDate),
                (6, DonationImportErrorCode.InactiveCatalogItem),
                (7, DonationImportErrorCode.MissingQuantity),
                (8, DonationImportErrorCode.NotAnItemLine),
            ],
            errors.Items.Select(e => (e.RowNumber, e.Code)));
        Assert.All(errors.Items, e => Assert.False(string.IsNullOrWhiteSpace(e.Message)));
    }

    [Fact]
    public async Task Import_RejectsALineThatIsNotInKg_EvenWhenTheCatalogItemUsesTheSameUnit()
    {
        var scenario = await SeedAsync(("Poivron", 18.75m));
        await SetUnitAsync(scenario.CatalogItemIds[0], "CA");

        var report = await ImportReportAsync(Export(Line(scenario.Code(0), "Poivron", 100, "Bon", unit: "CA")), scenario);

        Assert.Equal(
            (DonationImportStatus.NothingImported, 0, 1, 0m),
            (report.Import.Status, report.Import.RowsImported, report.Import.RowsRejected, report.Import.TotalValue));
        var error = Assert.Single((await GetAsync<PagedResult<DonationImportErrorDto>>($"{Route}/{report.Import.Id}/errors")).Items);
        Assert.Equal((2, DonationImportErrorCode.UnitMismatch), (error.RowNumber, error.Code));
        Assert.Equal(0, await DonationCountAsync(scenario.DocumentNumber));
    }

    [Fact]
    public async Task Import_ValuesALineInCases_WithItsWeight_AndTheQualityChosenWhenTheFileHasNone()
    {
        var scenario = await SeedAsync(("Poivron", 2.00m));

        var response = await ImportAsync(
            Export(Line(scenario.Code(0), "Poivron", 100, "", unit: "CA", weight: 550)), scenario, defaultQuality: "Moyen");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var import = (await response.Content.ReadFromJsonAsync<DonationImportReport>())!.Import;
        // 550 kg × $2.00 × 50 % (Moyen) = $550.00.
        Assert.Equal((DonationImportStatus.Imported, 1, 550.00m), (import.Status, import.RowsImported, import.TotalValue));
    }

    [Fact]
    public async Task Import_IsRefused_WhenTheChosenQualityIsUnknown()
    {
        var scenario = await SeedAsync(("Poivron", 2.00m));

        var response = await ImportAsync(Export(Line(scenario.Code(0), "Poivron", 10, "")), scenario, defaultQuality: "Excellent");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Import_RejectsEveryLine_WhenNoDonorHasTheCode()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m));
        var unknown = scenario with { DonorCode = "UNKNOWN-" + Guid.NewGuid().ToString("N")[..8] };

        var report = await ImportReportAsync(Export(Line(scenario.Code(0), "Citron lime", 48, "Bon")), unknown);

        Assert.Equal((DonationImportStatus.NothingImported, 0, 1), (report.Import.Status, report.Import.RowsImported, report.Import.RowsRejected));
        Assert.Equal([unknown.DonorCode], report.UnknownDonors);
        Assert.Equal(0, await DonationCountAsync(unknown.DocumentNumber));
    }

    [Fact]
    public async Task Import_AsksForConfirmation_WhenTheSameFileIsImportedAgain_AndNeverCreatesDuplicates()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m), ("Poivron", 18.75m));
        var bytes = Export(Line(scenario.Code(0), "Citron lime", 48, "Bon"), Line(scenario.Code(1), "Poivron", 100, "Moyen")).ToArray();
        var first = await ImportReportAsync(new MemoryStream(bytes), scenario);

        var again = await ImportAsync(new MemoryStream(bytes), scenario);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        using var problem = JsonDocument.Parse(await again.Content.ReadAsStringAsync());
        Assert.Equal(first.Import.Id, problem.RootElement.GetProperty("previousImportId").GetGuid());
        Assert.Equal("Sam Philanthropy", problem.RootElement.GetProperty("importedBy").GetString());

        var confirmed = await ImportReportAsync(new MemoryStream(bytes), scenario, confirmDuplicate: true);

        Assert.Equal((0, 2, 0m), (confirmed.Import.RowsImported, confirmed.Import.RowsAlreadyImported, confirmed.Import.TotalValue));
        Assert.Equal(2, await DonationCountAsync(scenario.DocumentNumber));
    }

    [Fact]
    public async Task Import_DoesNotDuplicateLines_FromTwoFilesThatOverlap()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m), ("Poivron", 18.75m), ("Tomate", 9.99m));
        await ImportReportAsync(
            Export(Line(scenario.Code(0), "Citron lime", 48, "Bon"), Line(scenario.Code(1), "Poivron", 100, "Moyen")),
            scenario);

        var second = await ImportReportAsync(
            Export(
                Line(scenario.Code(0), "Citron lime", 48, "Bon"),
                ["Commentaire", "", "", "Ajout", "", "", "", ""],
                Line(scenario.Code(1), "Poivron", 100, "Moyen"),
                Line(scenario.Code(2), "Tomate", 56, "Bon")),
            scenario);

        Assert.Equal((1, 2, 1), (second.Import.RowsImported, second.Import.RowsAlreadyImported, second.Import.RowsRejected));
        Assert.Equal(3, await DonationCountAsync(scenario.DocumentNumber));
    }

    [Fact]
    public async Task Import_SavesNothing_WhenItFailsMidway()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m), ("Poivron", 18.75m));
        await using (var context = factory.CreateDbContext())
        {
            await context.Database.ExecuteSqlRawAsync("""
                CREATE OR REPLACE FUNCTION crash_import() RETURNS trigger AS $$
                BEGIN RAISE EXCEPTION 'simulated crash'; END
                $$ LANGUAGE plpgsql;
                CREATE TRIGGER crash_import BEFORE INSERT ON food_items
                FOR EACH ROW WHEN (NEW.name = 'Panne simulée') EXECUTE FUNCTION crash_import();
                """);
        }

        try
        {
            await Record.ExceptionAsync(() => ImportAsync(
                Export(Line(scenario.Code(0), "Citron lime", 48, "Bon"), Line(scenario.Code(1), "Panne simulée", 100, "Moyen")),
                scenario));
        }
        finally
        {
            await using var context = factory.CreateDbContext();
            await context.Database.ExecuteSqlRawAsync("DROP TRIGGER crash_import ON food_items; DROP FUNCTION crash_import();");
        }

        await using var check = factory.CreateDbContext();
        Assert.Equal(0, await DonationCountAsync(scenario.DocumentNumber));
        Assert.False(await check.DonationImports.AnyAsync(i => i.DocumentNumber == scenario.DocumentNumber));
    }

    [Fact]
    public async Task Import_RecordsWhoImportedAndWhen_InTheHistory()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m));
        var before = DateTimeOffset.UtcNow;
        var report = await ImportReportAsync(Export(Line(scenario.Code(0), "Citron lime", 48, "Bon")), scenario, fileName: "COMA-000295.xlsx");

        var history = await GetAsync<PagedResult<DonationImportDto>>($"{Route}?pageSize=100");

        var entry = Assert.Single(history.Items, i => i.Id == report.Import.Id);
        Assert.Equal(("Sam Philanthropy", "COMA-000295.xlsx", scenario.DocumentNumber, "Boulangerie Saint-Laurent"), (entry.ImportedBy, entry.FileName, entry.DocumentNumber, entry.DonorName));
        Assert.InRange(entry.ImportedAt, before.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.True(history.TotalCount >= 1);
    }

    [Fact]
    public async Task Import_RefusesAnEmptyFile()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m));

        await AssertFileProblemAsync(
            await ImportAsync(new MemoryStream(), scenario),
            "No file was sent, or the file is empty. Send the Business Central export in a form field named file.");
    }

    [Fact]
    public async Task Import_RefusesAFileWithoutDonationLines()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m));

        await AssertFileProblemAsync(await ImportAsync(Export(), scenario), "The Lignes sheet has no donation line.");
    }

    [Theory]
    [InlineData("Type;N°;Quantité\nArticle;1000094;48")]
    [InlineData("ÿþT\u0000y\u0000p\u0000e\u0000")]
    public async Task Import_RefusesAMalformedOrBadlyEncodedFile(string content)
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m));

        await AssertFileProblemAsync(
            await ImportAsync(new MemoryStream(Encoding.Latin1.GetBytes(content)), scenario),
            "The file is not a valid Excel (.xlsx) file.");
    }

    [Fact]
    public async Task Import_RefusesAFileThatIsNotAnXlsxFile()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m));

        await AssertFileProblemAsync(
            await ImportAsync(Export(Line(scenario.Code(0), "Citron lime", 48, "Bon")), scenario, fileName: "export.csv"),
            "The file must be an Excel file (.xlsx).");
    }

    [Fact]
    public async Task Import_RefusesAnOversizedFile()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m));

        await AssertFileProblemAsync(
            await ImportAsync(new MemoryStream(new byte[10 * 1024 * 1024 + 1]), scenario),
            "The file is too large. The limit is 10 MB.");
    }

    [Fact]
    public async Task Import_RequiresTheDonorTheDocumentAndTheDate()
    {
        using var client = Client(PhilanthropyEmail, PhilanthropyObjectId);
        using var form = new MultipartFormDataContent { { File(Export()), "file", "export.xlsx" } };

        var response = await client.PostAsync(Route, form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["documentNumber", "donationDate", "donorCode"], problem!.Errors.Keys.Order());
    }

    [Fact]
    public async Task Import_IsRefused_ForARoleThatCannotManageDonations()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m));

        var response = await ImportAsync(Export(Line(scenario.Code(0), "Citron lime", 48, "Bon")), scenario, FinanceEmail, FinanceObjectId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Errors_ArePaginated()
    {
        var scenario = await SeedAsync(("Citron lime", 12.50m));
        var unmapped = Enumerable.Range(0, 5).Select(i => Line($"NONE-{i}-{Guid.NewGuid():N}"[..20], "Inconnu", 1, "Bon")).ToArray();
        var report = await ImportReportAsync(Export(unmapped), scenario);

        var page = await GetAsync<PagedResult<DonationImportErrorDto>>($"{Route}/{report.Import.Id}/errors?page=2&pageSize=2");

        Assert.Equal((2, 2, 5), (page.Page, page.PageSize, page.TotalCount));
        Assert.Equal([4, 5], page.Items.Select(e => e.RowNumber));
    }

    [Fact]
    public async Task Report_ReturnsNotFound_ForAnUnknownImport()
    {
        using var client = Client(PhilanthropyEmail, PhilanthropyObjectId);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Route}/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Route}/{Guid.NewGuid()}/errors")).StatusCode);
    }

    private async Task<Scenario> SeedAsync(params (string Name, decimal Price)[] items)
    {
        await using var context = factory.CreateDbContext();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var donor = new Donor { Name = "Boulangerie Saint-Laurent", BusinessCentralCode = $"F-{suffix}" };
        context.Donors.Add(donor);

        var catalogItems = items.Select(item => new CatalogItem
        {
            Name = item.Name,
            Category = "Fruits et légumes",
            BusinessCentralCode = $"{item.Name[..3]}-{suffix}-{Guid.NewGuid():N}"[..30],
            Unit = "KG",
            QualityClassCode = "A",
            Prices = [new Price { UnitPrice = item.Price, EffectiveDate = new DateOnly(2026, 11, 1) }],
        }).ToList();
        context.CatalogItems.AddRange(catalogItems);
        foreach (var catalogItem in catalogItems)
        {
            context.BcItemMappings.Add(new BcItemMapping
            {
                BusinessCentralCode = catalogItem.BusinessCentralCode,
                CatalogItem = catalogItem,
                ConfirmedByUserId = _supplyUserId,
            });
        }

        await context.SaveChangesAsync();
        return new Scenario(
            donor.BusinessCentralCode!,
            $"COMA-{suffix}",
            catalogItems.Select(c => c.BusinessCentralCode).ToList(),
            catalogItems.Select(c => c.Id).ToList());
    }

    private async Task AddPriceAsync(Guid catalogItemId, decimal unitPrice, DateOnly effectiveDate, bool replace = false)
    {
        await using var context = factory.CreateDbContext();
        if (replace)
        {
            await context.Prices.Where(p => p.CatalogItemId == catalogItemId).ExecuteDeleteAsync();
        }

        context.Prices.Add(new Price { CatalogItemId = catalogItemId, UnitPrice = unitPrice, EffectiveDate = effectiveDate });
        await context.SaveChangesAsync();
    }

    private async Task SetUnitAsync(Guid catalogItemId, string unit)
    {
        await using var context = factory.CreateDbContext();
        await context.CatalogItems.Where(c => c.Id == catalogItemId).ExecuteUpdateAsync(c => c.SetProperty(x => x.Unit, unit));
    }

    private async Task DeactivateAsync(Guid catalogItemId)
    {
        await using var context = factory.CreateDbContext();
        await context.CatalogItems.Where(c => c.Id == catalogItemId).ExecuteUpdateAsync(c => c.SetProperty(x => x.IsActive, false));
    }

    private async Task<int> DonationCountAsync(string documentNumber)
    {
        await using var context = factory.CreateDbContext();
        return await context.FoodItems.CountAsync(f => f.SourceKey != null && f.SourceKey.StartsWith(documentNumber + "/"));
    }

    private async Task<DonationImportReport> ImportReportAsync(
        Stream file, Scenario scenario, bool confirmDuplicate = false, string fileName = "export.xlsx")
    {
        var response = await ImportAsync(file, scenario, confirmDuplicate: confirmDuplicate, fileName: fileName);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DonationImportReport>())!;
    }

    private Task<HttpResponseMessage> ImportAsync(
        Stream file,
        Scenario scenario,
        string email = PhilanthropyEmail,
        string objectId = PhilanthropyObjectId,
        bool confirmDuplicate = false,
        string fileName = "export.xlsx",
        string? defaultQuality = null)
    {
        var client = Client(email, objectId);
        var form = new MultipartFormDataContent
        {
            { File(file), "file", fileName },
            { new StringContent(scenario.DonorCode), "donorCode" },
            { new StringContent(scenario.DocumentNumber), "documentNumber" },
            { new StringContent(DonationDate.ToString("yyyy-MM-dd")), "donationDate" },
            { new StringContent(confirmDuplicate ? "true" : "false"), "confirmDuplicate" },
        };
        if (defaultQuality is not null)
        {
            form.Add(new StringContent(defaultQuality), "defaultQuality");
        }

        return client.PostAsync(Route, form);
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

    private static async Task AssertFileProblemAsync(HttpResponseMessage response, string detail)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(("The file cannot be imported", detail), (problem!.Title, problem.Detail));
    }

    private static StreamContent File(Stream file)
    {
        var content = new StreamContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        return content;
    }

    private static User NewUser(string email, string name, string objectId, int roleId) => new()
    {
        Email = email,
        DisplayName = name,
        EntraObjectId = Guid.Parse(objectId),
        RoleId = roleId,
    };

    private static Task<int> RoleIdAsync(MoissonDbContext context, string code) =>
        context.Roles.Where(r => r.Code == code).Select(r => r.Id).SingleAsync();

    private sealed record Scenario(string DonorCode, string DocumentNumber, IReadOnlyList<string> ItemCodes, IReadOnlyList<Guid> CatalogItemIds)
    {
        public string Code(int index) => ItemCodes[index];
    }
}
