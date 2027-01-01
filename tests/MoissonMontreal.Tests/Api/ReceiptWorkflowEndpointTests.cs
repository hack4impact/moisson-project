using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Tests.Fixtures;
using Npgsql;

namespace MoissonMontreal.Tests.Api;

/// <summary>
/// Follows a donation from its entry to its receipt: preparing the draft, correcting it, finding it and exporting it.
/// </summary>
[Trait("Category", "Integration")]
public class ReceiptWorkflowEndpointTests(PermissionsApiFactory factory) : IClassFixture<PermissionsApiFactory>, IAsyncLifetime
{
    private static readonly Employee Philanthropy = new(RoleCodes.Philanthropy, "Sam Philanthropy", "dddddddd-0000-0000-0000-000000000001");
    private static readonly Employee Director = new(RoleCodes.SupplyDirector, "Dana Director", "dddddddd-0000-0000-0000-000000000002");
    private static readonly Employee Finance = new(RoleCodes.Finance, "Fred Finance", "dddddddd-0000-0000-0000-000000000003");
    private static readonly Employee Executive = new(RoleCodes.ExecutiveDirector, "Erin Executive", "dddddddd-0000-0000-0000-000000000005");
    private static readonly Employee Admin = new(RoleCodes.Admin, "Ada Admin", "dddddddd-0000-0000-0000-000000000004");

    private static readonly DateOnly DonationDate = new(2026, 11, 15);

    public async Task InitializeAsync()
    {
        await using var context = factory.CreateDbContext();
        if (await context.Users.AnyAsync(u => u.Email == Philanthropy.Email))
        {
            return;
        }

        foreach (var employee in new[] { Philanthropy, Director, Finance, Executive, Admin })
        {
            context.Users.Add(new User
            {
                Email = employee.Email,
                DisplayName = employee.Name,
                EntraObjectId = Guid.Parse(employee.ObjectId),
                RoleId = await context.Roles.Where(r => r.Code == employee.Role).Select(r => r.Id).SingleAsync(),
            });
        }

        await context.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task FromImport_PutsTheValuedFoodItemsOnADraft_AndLogsWhoPreparedIt()
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m), ("Fromage", 3.5m, 10m, "B", 50m));

        var receipt = await GetAsync(Philanthropy, await PrepareAsync(importId));

        // 10 kg x $4.00 x 100 % = $40.00, and 3.5 kg x $10.00 x 50 % = $17.50.
        Assert.Equal((ReceiptStatus.Draft, 57.50m, 13.5m, 2), (receipt.Summary.Status, receipt.Summary.TotalAmount, receipt.Summary.WeightKg, receipt.Summary.LineCount));
        Assert.Equal([17.50m, 40m], receipt.Lines.Select(l => l.Value));
        Assert.Equal(Philanthropy.Name, receipt.Summary.PreparedBy);
        var entry = Assert.Single(receipt.History);
        Assert.Equal((ReceiptEventKind.Created, Philanthropy.Name), (entry.Event, entry.By));
        Assert.True(receipt.CanEditLines);
        Assert.Equal([ReceiptAction.Submit, ReceiptAction.Cancel], receipt.AllowedActions.Order());
    }

    [Fact]
    public async Task FromImport_ReturnsTheSameDraft_WhenAskedTwiceAtOnce()
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));

        var ids = await Task.WhenAll(PrepareAsync(importId), PrepareAsync(importId), PrepareAsync(importId));

        Assert.Single(ids.Distinct());
        Assert.Single((await GetAsync(Philanthropy, ids[0])).Lines);
    }

    [Fact]
    public async Task FromImport_DoesNotBringBackARemovedLine()
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m), ("Fromage", 3m, 10m, "A", 100m));
        var receiptId = await PrepareAsync(importId);
        var bread = (await GetAsync(Philanthropy, receiptId)).Lines.Single(l => l.Description == "Pain");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(Philanthropy, HttpMethod.Delete, LineUrl(receiptId, bread))).StatusCode);

        Assert.Equal(receiptId, await PrepareAsync(importId));

        var receipt = await GetAsync(Philanthropy, receiptId);
        Assert.Equal(("Fromage", 30m), (Assert.Single(receipt.Lines).Description, receipt.Summary.TotalAmount));
    }

    [Fact]
    public async Task FromImport_ReturnsConflict_WhenEverythingIsOnASubmittedReceipt()
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));
        await ActAsync(Philanthropy, await PrepareAsync(importId), "submit");

        var response = await SendAsync(Philanthropy, HttpMethod.Post, "/api/receipts/from-import", new ReceiptFromImportRequest(importId));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Manual_UsesThePriceInEffectOnTheDonationDate_AndTheDefaultPercentage()
    {
        var (donorId, itemId) = await SeedPricedItemAsync((new DateOnly(2026, 11, 1), 4m), (new DateOnly(2026, 11, 20), 9m));

        var response = await SendAsync(Philanthropy, HttpMethod.Post, "/api/receipts/manual", new ManualDonationRequest(
            donorId, DonationDate, [new(itemId, 10m, "B", null), new(itemId, 2m, "B", 75m), new(itemId, 5m, "C", null)]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var receipt = await GetAsync(Philanthropy, (await response.Content.ReadFromJsonAsync<ReceiptPreparedDto>())!.ReceiptId);
        // 10 x 4 x 50 % = 20, 2 x 4 x 75 % = 6, and class C is worth nothing.
        Assert.Equal([0m, 6m, 20m], receipt.Lines.Select(l => l.Value).Order());
        Assert.All(receipt.Lines, l => Assert.Equal((4m, new DateOnly(2026, 11, 1)), (l.UnitPrice, l.PriceEffectiveDate)));
        Assert.Equal((26m, 12m), (receipt.Summary.TotalAmount, receipt.Summary.WeightKg));
    }

    [Fact]
    public async Task Manual_ListsEveryRefusedField_AndSavesNothing()
    {
        var (donorId, itemId) = await SeedPricedItemAsync((new DateOnly(2026, 11, 1), 4m));

        var response = await SendAsync(Philanthropy, HttpMethod.Post, "/api/receipts/manual", new ManualDonationRequest(
            donorId, DonationDate, [new(itemId, 0m, "B", 90m), new(Guid.NewGuid(), 1m, "A", null), new(itemId, 1m, "Z", null)]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors;
        Assert.Equal(
            ["Lines[0].QualityPercent", "Lines[0].Quantity", "Lines[1].CatalogItemId", "Lines[2].QualityClass"],
            errors.Keys.Order(StringComparer.Ordinal));
        await using var context = factory.CreateDbContext();
        Assert.False(await context.FoodItems.AnyAsync(f => f.DonorId == donorId));
    }

    [Fact]
    public async Task Manual_RefusesAFutureDate_AndADateWithoutPrice()
    {
        var (donorId, itemId) = await SeedPricedItemAsync((new DateOnly(2026, 11, 1), 4m));

        foreach (var (date, field) in new[] { (DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3), "DonationDate"), (new DateOnly(2026, 10, 1), "Lines[0].CatalogItemId") })
        {
            var response = await SendAsync(
                Philanthropy, HttpMethod.Post, "/api/receipts/manual", new ManualDonationRequest(donorId, date, [new(itemId, 1m, "A", null)]));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal([field], (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);
        }
    }

    [Fact]
    public async Task UpdateLine_RecalculatesTheTotal_KeepsThePrice_AndLogsBeforeAndAfter()
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));
        var receiptId = await PrepareAsync(importId);
        var line = (await GetAsync(Philanthropy, receiptId)).Lines.Single();

        var response = await SendAsync(Philanthropy, HttpMethod.Put, LineUrl(receiptId, line), new ReceiptLineRequest(8m, "B", 60m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var receipt = (await response.Content.ReadFromJsonAsync<ReceiptDetailDto>())!;
        Assert.Equal((4m, "B", 60m, 19.20m), (receipt.Lines[0].UnitPrice, receipt.Lines[0].QualityClass, receipt.Lines[0].QualityPercent, receipt.Summary.TotalAmount));
        var change = receipt.History.Last();
        Assert.Equal((ReceiptEventKind.LineChanged, "10 KG, A, 100 %", "8 KG, B, 60 %"), (change.Event, change.OldValues, change.NewValues));
    }

    [Fact]
    public async Task UpdateLine_IsRefused_OutsideTheRange_OnceSubmitted_AndForFinance()
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));
        var receiptId = await PrepareAsync(importId);
        var url = LineUrl(receiptId, (await GetAsync(Philanthropy, receiptId)).Lines.Single());

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(Philanthropy, HttpMethod.Put, url, new ReceiptLineRequest(8m, "B", 80m))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(Finance, HttpMethod.Put, url, new ReceiptLineRequest(8m, "A", null))).StatusCode);
        await ActAsync(Philanthropy, receiptId, "submit");
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(Philanthropy, HttpMethod.Put, url, new ReceiptLineRequest(8m, "A", null))).StatusCode);
        Assert.Equal(40m, (await GetAsync(Philanthropy, receiptId)).Summary.TotalAmount);
    }

    [Fact]
    public async Task Submit_IsRefused_WithoutAnyFoodItem()
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));
        var receiptId = await PrepareAsync(importId);
        await SendAsync(Philanthropy, HttpMethod.Delete, LineUrl(receiptId, (await GetAsync(Philanthropy, receiptId)).Lines.Single()));

        var response = await SendAsync(Philanthropy, HttpMethod.Post, $"/api/receipts/{receiptId}/submit");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Approve_IsRefused_ToTheOneWhoPreparedTheReceipt_EvenIfSomeoneElseSubmittedIt()
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));
        var receiptId = await PrepareAsync(importId, Admin);
        await ActAsync(Philanthropy, receiptId, "submit");

        var response = await SendAsync(Admin, HttpMethod.Post, $"/api/receipts/{receiptId}/approve-level-1");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain(ReceiptAction.ApproveLevel1, (await GetAsync(Admin, receiptId)).AllowedActions);
        Assert.Contains(ReceiptAction.ApproveLevel1, (await GetAsync(Director, receiptId)).AllowedActions);
        Assert.DoesNotContain((await ListAsync(Admin, "toApprove=true&pageSize=100")).Items, r => r.Id == receiptId);
        Assert.Contains((await ListAsync(Director, "toApprove=true&pageSize=100")).Items, r => r.Id == receiptId);
        Assert.DoesNotContain((await ListAsync(Finance, "toApprove=true&pageSize=100")).Items, r => r.Id == receiptId);
    }

    [Fact]
    public async Task IssuedReceipt_KeepsItsFullHistory_AndItsReplacementCanBeCorrected()
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));
        var receiptId = await PrepareAsync(importId);
        await IssueAsync(receiptId);
        var issued = await GetAsync(Philanthropy, receiptId);
        Assert.Equal(6, issued.History.Count);
        Assert.NotNull(issued.Summary.ReceiptNumber);
        Assert.False(issued.CanEditLines);

        var replace = await SendAsync(Philanthropy, HttpMethod.Post, $"/api/receipts/{receiptId}/replace", new ReceiptReasonRequest("Mauvaise quantité"));
        Assert.True(replace.IsSuccessStatusCode, await replace.Content.ReadAsStringAsync());
        var cancelled = await GetAsync(Philanthropy, receiptId);
        var draft = await GetAsync(Philanthropy, cancelled.ReplacedByReceiptId!.Value);
        Assert.Equal((ReceiptStatus.Cancelled, issued.Summary.ReceiptNumber), (cancelled.Summary.Status, draft.ReplacesReceiptNumber));
        Assert.Equal(ReceiptEventKind.Created, draft.History[0].Event);

        var edit = await SendAsync(Philanthropy, HttpMethod.Put, LineUrl(draft.Summary.Id, draft.Lines.Single()), new ReceiptLineRequest(5m, "A", null));

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(20m, (await GetAsync(Philanthropy, draft.Summary.Id)).Summary.TotalAmount);
        var old = await GetAsync(Philanthropy, receiptId);
        Assert.Equal((40m, 10m), (old.Summary.TotalAmount, old.Lines.Single().Quantity));
    }

    [Theory]
    [InlineData("UPDATE receipt_events SET item_name = 'x'")]
    [InlineData("DELETE FROM receipt_events")]
    [InlineData("UPDATE receipt_status_changes SET reason = 'x'")]
    [InlineData("DELETE FROM receipt_status_changes")]
    public async Task AuditLog_CannotBeChanged(string sql)
    {
        var (importId, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));
        await ActAsync(Philanthropy, await PrepareAsync(importId), "submit");
        await using var context = factory.CreateDbContext();

        var error = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(sql));

        Assert.Equal(PostgresErrorCodes.IntegrityConstraintViolation, error.SqlState);
    }

    [Fact]
    public async Task List_FindsByDonorNumberDocumentStatusAndDate()
    {
        var (importId, documentNumber) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));
        var receiptId = await PrepareAsync(importId);
        await IssueAsync(receiptId);
        var receipt = (await GetAsync(Finance, receiptId)).Summary;
        var day = receipt.Date.ToString("yyyy-MM-dd");

        foreach (var query in new[]
        {
            $"q={receipt.ReceiptNumber}", $"q={documentNumber}", $"q={Uri.EscapeDataString(receipt.DonorName.ToUpperInvariant())}",
            $"donorId={receipt.DonorId}", $"donorId={receipt.DonorId}&from={day}&to={day}", $"donorId={receipt.DonorId}&status=Issued&status=Draft",
        })
        {
            Assert.Equal([receiptId], (await ListAsync(Finance, query)).Items.Select(r => r.Id));
        }

        foreach (var query in new[]
        {
            $"donorId={receipt.DonorId}&status=Draft", $"donorId={receipt.DonorId}&to={receipt.Date.AddDays(-1):yyyy-MM-dd}",
            $"donorId={receipt.DonorId}&from={receipt.Date.AddDays(1):yyyy-MM-dd}", $"q=%25&donorId={receipt.DonorId}", "q=introuvable-xyz",
        })
        {
            Assert.Empty((await ListAsync(Finance, query)).Items);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(Finance, HttpMethod.Get, "/api/receipts?pageSize=101")).StatusCode);
    }

    [Fact]
    public async Task Export_WritesOneRowPerFoodItem_ForExcelInFrench_AndNeutralizesFormulas()
    {
        var (importId, documentNumber) = await SeedImportAsync(("=HYPERLINK(\"x\")", 1234.5m, 4.1234m, "B", 50m), ("Pain", 10m, 4m, "A", 100m));
        await PrepareAsync(importId);

        var response = await SendAsync(Finance, HttpMethod.Get, $"/api/receipts/export?q={documentNumber}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var rows = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, rows.Length);
        Assert.StartsWith("\"Numéro de reçu\";\"Statut\"", rows[0]);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\"", rows[1]);
        Assert.Contains(";1234,50;\"KG\";4,1234;\"B\";50,00;2545,17;", rows[1]);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(Philanthropy, HttpMethod.Get, "/api/receipts/export")).StatusCode);
    }

    [Fact]
    public async Task DonorActivity_CountsOnlyTheIssuedReceipts()
    {
        var (first, _) = await SeedImportAsync(("Pain", 10m, 4m, "A", 100m));
        var receiptId = await PrepareAsync(first);
        var donorId = (await GetAsync(Philanthropy, receiptId)).Summary.DonorId;

        Assert.Equal(new DonorActivityDto(1, 0, 0m), await ActivityAsync(donorId));
        await IssueAsync(receiptId);
        Assert.Equal(new DonorActivityDto(1, 1, 40m), await ActivityAsync(donorId));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(Philanthropy, HttpMethod.Get, $"/api/donors/{Guid.NewGuid()}/activity")).StatusCode);
    }

    [Fact]
    public async Task Dashboard_CountsTheDonationsOfTheMonth()
    {
        var before = await DashboardAsync();
        var (donorId, itemId) = await SeedPricedItemAsync((new DateOnly(2026, 11, 1), 4m));
        var today = MoissonMontreal.Api.Receipts.ReceiptDocumentService.ToMontrealDate(DateTimeOffset.UtcNow);
        var response = await SendAsync(
            Philanthropy, HttpMethod.Post, "/api/receipts/manual", new ManualDonationRequest(donorId, today, [new(itemId, 10m, "A", null)]));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var after = await DashboardAsync();

        Assert.Equal(
            (before.DonationCount + 1, before.TotalValue + 40m, before.TotalWeightKg + 10m),
            (after.DonationCount, after.TotalValue, after.TotalWeightKg));
    }

    [Fact]
    public async Task PriceGrid_IsChangedOnlyByTheAdmin_AndKeepsTheHistory()
    {
        var (_, itemId) = await SeedPricedItemAsync((new DateOnly(2026, 11, 1), 4m));
        var url = $"/api/catalog-items/{itemId}/prices";
        var request = new PriceRequest(5.25m, new DateOnly(2026, 12, 1), " Liste de décembre ");

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(Finance, HttpMethod.Post, url, request)).StatusCode);
        var created = await SendAsync(Admin, HttpMethod.Post, url, request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var price = (await created.Content.ReadFromJsonAsync<PriceDto>())!;
        Assert.Equal(("Liste de décembre", Admin.Name), (price.Source, price.CreatedBy));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(Admin, HttpMethod.Post, url, request)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(Admin, HttpMethod.Post, url, request with { UnitPrice = 0m })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Admin, HttpMethod.Delete, $"{url}/{price.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(Admin, HttpMethod.Delete, $"{url}/{price.Id}")).StatusCode);
    }

    [Fact]
    public async Task RemovedCatalogItem_LeavesTheGrid_AndCanComeBack()
    {
        var (_, itemId) = await SeedPricedItemAsync((new DateOnly(2026, 11, 1), 4m));

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(Philanthropy, HttpMethod.Delete, $"/api/catalog-items/{itemId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Admin, HttpMethod.Delete, $"/api/catalog-items/{itemId}")).StatusCode);
        Assert.DoesNotContain(await CatalogAsync(""), i => i.Id == itemId);
        Assert.Contains(await CatalogAsync("?includeInactive=true"), i => i.Id == itemId && !i.IsActive);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Admin, HttpMethod.Post, $"/api/catalog-items/{itemId}/restore")).StatusCode);
        Assert.Contains(await CatalogAsync(""), i => i.Id == itemId);
    }

    [Fact]
    public async Task QualityPercentage_ChangesOnlyForClassB_AndOnlyByTheAdmin()
    {
        var request = new QualityClassRequest(55m, 50m, 75m);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(Finance, HttpMethod.Put, "/api/quality-classes/B", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(Admin, HttpMethod.Put, "/api/quality-classes/A", request)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(Admin, HttpMethod.Put, "/api/quality-classes/Z", request)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(Admin, HttpMethod.Put, "/api/quality-classes/B", request with { Percentage = 80m })).StatusCode);
        try
        {
            var response = await SendAsync(Admin, HttpMethod.Put, "/api/quality-classes/B", request);
            Assert.Equal(55m, (await response.Content.ReadFromJsonAsync<QualityClassDto>())!.Percentage);
        }
        finally
        {
            await SendAsync(Admin, HttpMethod.Put, "/api/quality-classes/B", new QualityClassRequest(50m, 50m, 75m));
        }
    }

    private static string LineUrl(Guid receiptId, ReceiptLineDto line) => $"/api/receipts/{receiptId}/lines/{line.FoodItemId}";

    /// <summary>
    /// Saves a donor and an import whose food items are already valued, as the Business Central import does.
    /// </summary>
    private async Task<(Guid ImportId, string DocumentNumber)> SeedImportAsync(params (string Name, decimal Quantity, decimal Price, string Quality, decimal Percent)[] items)
    {
        await using var context = factory.CreateDbContext();
        var documentNumber = "PO-" + Guid.NewGuid().ToString("N")[..10];
        var donor = TestDonors.Complete("Donateur " + documentNumber);
        var user = await context.Users.SingleAsync(u => u.Email == Philanthropy.Email);
        var import = new DonationImport
        {
            DocumentNumber = documentNumber,
            Donor = donor,
            DonorCode = "F-" + documentNumber,
            DonationDate = DonationDate,
            FileName = "export.xlsx",
            FileSha256 = new string('a', 64),
            ImportedByUserId = user.Id,
        };
        context.DonationImports.Add(import);
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i];
            context.FoodItems.Add(new FoodItem
            {
                Donor = donor,
                DonationImport = import,
                SourceKey = $"{documentNumber}/{i}",
                Name = item.Name,
                Quantity = item.Quantity,
                Unit = "KG",
                DonationDate = DonationDate,
                Quality = item.Quality,
                UnitPrice = item.Price,
                PriceEffectiveDate = new DateOnly(2026, 11, 1),
                QualityPercent = item.Percent,
                Value = Math.Round(item.Quantity * item.Price * item.Percent / 100m, 2, MidpointRounding.AwayFromZero),
            });
        }

        await context.SaveChangesAsync();
        return (import.Id, documentNumber);
    }

    private async Task<(Guid DonorId, Guid ItemId)> SeedPricedItemAsync(params (DateOnly Date, decimal Price)[] prices)
    {
        await using var context = factory.CreateDbContext();
        var donor = TestDonors.Complete("Donateur " + Guid.NewGuid().ToString("N")[..10]);
        var item = TestCatalogItems.Create("Pain " + Guid.NewGuid().ToString("N")[..10]);
        item.Prices = [.. prices.Select(p => new Price { EffectiveDate = p.Date, UnitPrice = p.Price })];
        context.Donors.Add(donor);
        context.CatalogItems.Add(item);
        await context.SaveChangesAsync();
        return (donor.Id, item.Id);
    }

    private async Task<Guid> PrepareAsync(Guid importId, Employee? employee = null)
    {
        var response = await SendAsync(employee ?? Philanthropy, HttpMethod.Post, "/api/receipts/from-import", new ReceiptFromImportRequest(importId));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ReceiptPreparedDto>())!.ReceiptId;
    }

    private async Task IssueAsync(Guid receiptId)
    {
        await ActAsync(Philanthropy, receiptId, "submit");
        await ActAsync(Director, receiptId, "approve-level-1");
        await ActAsync(Finance, receiptId, "approve-level-2");
        await ActAsync(Executive, receiptId, "approve-level-3");
        await ActAsync(Philanthropy, receiptId, "issue");
    }

    private async Task ActAsync(Employee employee, Guid receiptId, string action)
    {
        var response = await SendAsync(employee, HttpMethod.Post, $"/api/receipts/{receiptId}/{action}");
        Assert.True(response.IsSuccessStatusCode, $"{action}: {await response.Content.ReadAsStringAsync()}");
    }

    private Task<ReceiptDetailDto> GetAsync(Employee employee, Guid receiptId) => ReadAsync<ReceiptDetailDto>(employee, $"/api/receipts/{receiptId}");

    private Task<PagedResult<ReceiptSummaryDto>> ListAsync(Employee employee, string query) =>
        ReadAsync<PagedResult<ReceiptSummaryDto>>(employee, $"/api/receipts?{query}");

    private Task<DonorActivityDto> ActivityAsync(Guid donorId) => ReadAsync<DonorActivityDto>(Philanthropy, $"/api/donors/{donorId}/activity");

    private Task<DashboardDto> DashboardAsync() => ReadAsync<DashboardDto>(Finance, "/api/dashboard");

    private Task<CatalogItemDto[]> CatalogAsync(string query) => ReadAsync<CatalogItemDto[]>(Admin, "/api/catalog-items" + query);

    private async Task<T> ReadAsync<T>(Employee employee, string url)
    {
        var response = await SendAsync(employee, HttpMethod.Get, url);
        Assert.True(response.IsSuccessStatusCode, $"{url}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<HttpResponseMessage> SendAsync(Employee employee, HttpMethod method, string url, object? body = null)
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", factory.CreateToken(email: employee.Email, objectId: employee.ObjectId));
        using var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body, body.GetType()) };
        return await client.SendAsync(request);
    }

    private sealed record Employee(string Role, string Name, string ObjectId)
    {
        public string Email => $"{Role.ToLowerInvariant()}.workflow@moissonmontreal.org";
    }
}
