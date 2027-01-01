using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Api.Pricing;
using MoissonMontreal.Api.Receipts;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Tests.Fixtures;
using Npgsql;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class ReceiptDocumentEndpointTests(PermissionsApiFactory factory) : IClassFixture<PermissionsApiFactory>, IAsyncLifetime
{
    private static readonly Employee Philanthropy = new(RoleCodes.Philanthropy, "Sam Philanthropy", "cccccccc-0000-0000-0000-000000000001");
    private static readonly Employee Director = new(RoleCodes.SupplyDirector, "Dana Director", "cccccccc-0000-0000-0000-000000000002");
    private static readonly Employee Finance = new(RoleCodes.Finance, "Fred Finance", "cccccccc-0000-0000-0000-000000000003");
    private static readonly Employee Executive = new(RoleCodes.ExecutiveDirector, "Erin Executive", "cccccccc-0000-0000-0000-000000000005");

    private static readonly DateOnly November1 = new(2026, 11, 1);
    private static readonly DateOnly November3 = new(2026, 11, 3);
    private static readonly DateOnly November10 = new(2026, 11, 10);

    public async Task InitializeAsync()
    {
        await using var context = factory.CreateDbContext();
        if (await context.Users.AnyAsync(u => u.Email == Philanthropy.Email))
        {
            return;
        }

        foreach (var employee in new[] { Philanthropy, Director, Finance, Executive })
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
    public async Task IssuedReceipt_IsGeneratedFromTheCalculatedValues_AndShowsItsNumber()
    {
        var receiptId = await CreateValuedReceiptAsync("Épicerie Côté & Fils");

        await ApproveAsync(receiptId);
        var issue = await PostAsync(Philanthropy, receiptId, "issue");
        var number = (await issue.Content.ReadFromJsonAsync<ReceiptStatusChangeDto>())?.ReceiptNumber;
        var response = await GetPdfAsync(Philanthropy, receiptId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"{number}.pdf", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName);
        var text = PdfText.Read(await response.Content.ReadAsByteArrayAsync());
        // The receipt shows the total only, never the calculation. Bread: 12.50 kg × $4.00 × 50 % (class B default) = $25.00. Cheese: 3 kg × $10.00 × 100 % = $30.00. Total $55.00.
        Assert.Contains(number!, text.All);
        Assert.Contains("Épicerie Côté & Fils", text.All);
        Assert.Contains("Denrées alimentaires", text.All);
        Assert.DoesNotContain("Pain de blé", text.All);
        Assert.DoesNotContain("25,00 $", text.All);
        Assert.DoesNotContain("30,00 $", text.All);
        Assert.Contains("55,00 $", text.All);
        Assert.Contains("2026-11-03 au / to 2026-11-10", text.All);
        Assert.Contains(TestReceiptIssuer.RegistrationNumber, text.All);
        Assert.Contains(ReceiptDocumentService.ToMontrealDate(DateTimeOffset.UtcNow).ToString("yyyy-MM-dd"), text.All);
    }

    [Fact]
    public async Task LaterChangeToTheDonorOrFoodItem_DoesNotChangeAnIssuedReceipt()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie Saint-Éloi");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");

        await using (var context = factory.CreateDbContext())
        {
            var donorId = await context.Receipts.Where(r => r.Id == receiptId).Select(r => r.DonorId).SingleAsync();
            await context.Donors.Where(d => d.Id == donorId).ExecuteUpdateAsync(d => d
                .SetProperty(x => x.Name, "Nouveau nom inc.")
                .SetProperty(x => x.Address, "1, rue Changée")
                .SetProperty(x => x.PostalCode, (string?)null));
            await context.FoodItems.Where(f => f.DonorId == donorId).ExecuteUpdateAsync(f => f.SetProperty(x => x.Name, "Nom modifié"));
        }

        var text = PdfText.Read(await (await GetPdfAsync(Philanthropy, receiptId)).Content.ReadAsByteArrayAsync());

        Assert.Contains("Boulangerie Saint-Éloi", text.All);
        Assert.Contains("4500, boulevard Saint-Laurent", text.All);
        Assert.Contains("H2T 1R2", text.All);
        Assert.DoesNotContain("Nouveau nom", text.All);

        await using var verification = factory.CreateDbContext();
        Assert.DoesNotContain("Nom modifié", await verification.ReceiptItems.Where(i => i.ReceiptId == receiptId).Select(i => i.Description).ToListAsync());
    }

    [Fact]
    public async Task Issue_IsRefused_WithAnExplicitMessage_WhenTheDonorAddressIsIncomplete()
    {
        var receiptId = await CreateValuedReceiptAsync("Ferme sans adresse", donor => donor.PostalCode = null);
        await ApproveAsync(receiptId);

        var response = await PostAsync(Philanthropy, receiptId, "issue");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var problems = problem.GetProperty("problems").EnumerateArray().Select(p => p.GetString()).ToList();
        Assert.Contains(problems, p => p!.Contains("postal code is missing", StringComparison.Ordinal));
        await using var context = factory.CreateDbContext();
        var receipt = await context.Receipts.AsNoTracking().SingleAsync(r => r.Id == receiptId);
        Assert.Equal(ReceiptStatus.Approved, receipt.Status);
        Assert.Null(receipt.ReceiptNumber);
    }

    [Fact]
    public async Task Signature_IsOnTheIssuedReceipt_NotOnThePreview_AndANewOneDoesNotChangeIt()
    {
        var receiptId = await CreateValuedReceiptAsync("Ferme signée");
        await ApproveAsync(receiptId);
        Assert.Equal(0, PdfText.Read(await (await GetPdfAsync(Philanthropy, receiptId)).Content.ReadAsByteArrayAsync()).ImageCount);

        await PostAsync(Philanthropy, receiptId, "issue");
        Assert.Equal(1, PdfText.Read(await (await GetPdfAsync(Philanthropy, receiptId)).Content.ReadAsByteArrayAsync()).ImageCount);

        await using var context = factory.CreateDbContext();
        context.ReceiptSignatures.Add(new ReceiptSignature { Image = TestReceiptIssuer.OtherSignature });
        await context.SaveChangesAsync();
        using var scope = factory.Services.CreateScope();
        var document = await scope.ServiceProvider.GetRequiredService<ReceiptDocumentService>().BuildAsync(receiptId);
        Assert.Equal(TestReceiptIssuer.Signature, document.Signature);
    }

    [Fact]
    public async Task Issue_IsRefused_WhenThereIsNoSignature()
    {
        var receiptId = await CreateValuedReceiptAsync("Ferme sans signature");
        await ApproveAsync(receiptId);
        await using var context = factory.CreateDbContext();
        await context.Database.ExecuteSqlRawAsync("TRUNCATE receipt_signatures");
        try
        {
            var response = await PostAsync(Philanthropy, receiptId, "issue");

            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Contains("signature of the receipts is not configured", await response.Content.ReadAsStringAsync());
        }
        finally
        {
            context.ReceiptSignatures.Add(new ReceiptSignature { Image = TestReceiptIssuer.Signature });
            await context.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(Philanthropy, receiptId, "issue")).StatusCode);
    }

    [Fact]
    public async Task RefusedIssue_DoesNotUseANumber()
    {
        var incomplete = await CreateValuedReceiptAsync("Ferme sans ville", donor => donor.City = " ");
        var complete = await CreateValuedReceiptAsync("Ferme complète");
        await ApproveAsync(incomplete);
        await ApproveAsync(complete);

        await PostAsync(Philanthropy, incomplete, "issue");
        var number = (await (await PostAsync(Philanthropy, complete, "issue")).Content.ReadFromJsonAsync<ReceiptStatusChangeDto>())?.ReceiptNumber;

        await using var context = factory.CreateDbContext();
        var last = await context.ReceiptNumberCounters.Where(c => c.Series == ReceiptNumber.Series).Select(c => c.LastNumber).SingleAsync();
        Assert.Equal(ReceiptNumber.Format(last), number);
    }

    [Fact]
    public async Task Preview_IsRefused_WithAnExplicitMessage_WhenTheDonorAddressIsIncomplete()
    {
        var receiptId = await CreateValuedReceiptAsync("Ferme sans adresse", donor => donor.Address = null);

        var response = await GetPdfAsync(Philanthropy, receiptId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("street address is missing", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task ReceiptNotIssuedYet_IsAPreview_FromTheCurrentDonorProfile()
    {
        var receiptId = await CreateValuedReceiptAsync("Marché Jean-Talon");

        var response = await GetPdfAsync(Philanthropy, receiptId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = PdfText.Read(await response.Content.ReadAsByteArrayAsync());
        Assert.Contains("APERÇU", text.All);
        Assert.Contains("Marché Jean-Talon", text.All);
        Assert.DoesNotContain("DEN_", text.All);
    }

    [Fact]
    public async Task Replace_CancelsTheIssuedReceipt_AndCreatesADraftThatRefersToIt()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie à remplacer");
        await ApproveAsync(receiptId);
        var number = (await (await PostAsync(Philanthropy, receiptId, "issue")).Content.ReadFromJsonAsync<ReceiptStatusChangeDto>())?.ReceiptNumber;

        var response = await PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("Mauvaise adresse du donateur"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var replacement = await response.Content.ReadFromJsonAsync<ReceiptReplacementDto>();
        Assert.Equal(number, replacement?.CancelledReceiptNumber);
        await using var context = factory.CreateDbContext();
        var original = await context.Receipts.AsNoTracking().Include(r => r.StatusChanges).SingleAsync(r => r.Id == receiptId);
        var copy = await context.Receipts.AsNoTracking().Include(r => r.Items).SingleAsync(r => r.Id == replacement!.ReplacementReceiptId);
        Assert.Equal(ReceiptStatus.Cancelled, original.Status);
        Assert.Equal(number, original.ReceiptNumber);
        Assert.Contains(original.StatusChanges, c => c.ToStatus == ReceiptStatus.Cancelled && c.Reason == "Mauvaise adresse du donateur");
        Assert.Equal(ReceiptStatus.Draft, copy.Status);
        Assert.Equal(receiptId, copy.ReplacesReceiptId);
        Assert.Null(copy.ReceiptNumber);
        Assert.Equal(original.TotalAmount, copy.TotalAmount);
        Assert.Equal(2, copy.Items.Count);
    }

    [Fact]
    public async Task IssuedReplacement_StatesTheReceiptItReplaces_AndTheCancelledReceiptStaysReadable()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie à remplacer");
        await ApproveAsync(receiptId);
        var number = (await (await PostAsync(Philanthropy, receiptId, "issue")).Content.ReadFromJsonAsync<ReceiptStatusChangeDto>())?.ReceiptNumber;
        var replacement = await (await PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("Mauvaise quantité")))
            .Content.ReadFromJsonAsync<ReceiptReplacementDto>();

        await PostAsync(Philanthropy, replacement!.ReplacementReceiptId, "submit");
        await ApproveAsync(replacement.ReplacementReceiptId, alreadySubmitted: true);
        var newNumber = (await (await PostAsync(Philanthropy, replacement.ReplacementReceiptId, "issue")).Content.ReadFromJsonAsync<ReceiptStatusChangeDto>())?.ReceiptNumber;

        var replacementText = PdfText.Read(await (await GetPdfAsync(Philanthropy, replacement.ReplacementReceiptId)).Content.ReadAsByteArrayAsync());
        var cancelledText = PdfText.Read(await (await GetPdfAsync(Philanthropy, receiptId)).Content.ReadAsByteArrayAsync());
        Assert.NotEqual(number, newNumber);
        Assert.Contains(newNumber!, replacementText.All);
        Assert.Contains($"Ce reçu annule et remplace le reçu n° {number}", replacementText.All);
        Assert.Contains(number!, cancelledText.All);
        Assert.Contains("REÇU ANNULÉ", cancelledText.All);
    }

    [Fact]
    public async Task Replace_IsRefused_WhenTheReceiptIsNotIssued()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie en brouillon");

        var response = await PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("Erreur"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Replace_RequiresAReason()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie sans raison");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");

        var response = await PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("  "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Pdf_RequiresThePermissionToManageReceipts()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie protégée");

        var response = await GetPdfAsync(Finance, receiptId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Pdf_Returns404_ForAnUnknownReceipt()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await GetPdfAsync(Philanthropy, Guid.NewGuid())).StatusCode);
    }

    [Theory]
    [InlineData("UPDATE receipts SET donor_name = 'Autre' WHERE id = @id")]
    [InlineData("UPDATE receipts SET total_amount = total_amount + 1 WHERE id = @id")]
    [InlineData("UPDATE receipts SET status = 'Draft' WHERE id = @id")]
    [InlineData("DELETE FROM receipts WHERE id = @id")]
    [InlineData("UPDATE receipt_items SET quantity = quantity + 1 WHERE receipt_id = @id")]
    [InlineData("UPDATE receipt_items SET description = 'Autre' WHERE receipt_id = @id")]
    [InlineData("DELETE FROM receipt_items WHERE receipt_id = @id")]
    public async Task Database_RefusesAnyChangeToAnIssuedReceipt(string sql)
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie figée");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");

        await using var context = factory.CreateDbContext();
        var e = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync(sql, new NpgsqlParameter("id", receiptId)));

        Assert.StartsWith("tr_", e.ConstraintName);
        Assert.Contains("is issued and", e.MessageText);
    }

    [Fact]
    public async Task Database_RefusesANewLineOnAnIssuedReceipt()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie figée");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");

        await using var context = factory.CreateDbContext();
        var donorId = await context.Receipts.Where(r => r.Id == receiptId).Select(r => r.DonorId).SingleAsync();
        var extra = new FoodItem { DonorId = donorId, Name = "Ajout", Quantity = 1m, Unit = "kg", DonationDate = November3, Quality = "A" };
        context.FoodItems.Add(extra);
        await context.SaveChangesAsync();
        context.ReceiptItems.Add(new ReceiptItem
        {
            ReceiptId = receiptId,
            DonorId = donorId,
            FoodItemId = extra.Id,
            Quantity = 1m,
            Unit = "kg",
            UnitPrice = 1m,
            QualityPercent = 100m,
        });

        await PostgresConstraintAssertions.AssertViolatesConstraintAsync(context, "tr_receipt_items_issued_read_only");
    }

    [Fact]
    public async Task CancellingAnIssuedReceipt_IsStillAllowedByTheDatabase()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie annulée");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");

        var response = await PostAsync(Philanthropy, receiptId, "cancel", new ReceiptReasonRequest("Don en double"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("Ferme du maïs 🌽")]
    [InlineData("寿司 Montréal")]
    public async Task Issue_IsRefused_WhenTheDonorNameCannotBePrinted_AndDoesNotUseANumber(string donorName)
    {
        var receiptId = await CreateValuedReceiptAsync(donorName);
        await ApproveAsync(receiptId);
        var before = await LastNumberAsync();

        var issue = await PostAsync(Philanthropy, receiptId, "issue");
        var preview = await GetPdfAsync(Philanthropy, receiptId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, issue.StatusCode);
        Assert.Contains("cannot print", (await issue.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, preview.StatusCode);
        Assert.Equal(before, await LastNumberAsync());
        await using var context = factory.CreateDbContext();
        Assert.Equal(ReceiptStatus.Approved, await context.Receipts.Where(r => r.Id == receiptId).Select(r => r.Status).SingleAsync());
    }

    [Fact]
    public async Task SimultaneousReplacements_CreateOnlyOneReplacement()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie pressée");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");

        var responses = await Task.WhenAll(
            PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("Erreur 1")),
            PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("Erreur 2")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        await using var context = factory.CreateDbContext();
        Assert.Equal(1, await context.Receipts.CountAsync(r => r.ReplacesReceiptId == receiptId));
    }

    [Fact]
    public async Task ReplacingTheReplacedReceiptAgain_IsRefused()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie remplacée");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");
        await PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("Erreur"));

        var again = await PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("Encore"));

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Replacement_CannotBeCancelled_BeforeItIsIssued()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie à remplacer");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");
        var replacement = await (await PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("Mauvaise quantité")))
            .Content.ReadFromJsonAsync<ReceiptReplacementDto>();

        var cancelDraft = await PostAsync(Philanthropy, replacement!.ReplacementReceiptId, "cancel", new ReceiptReasonRequest("Annulé par erreur"));
        var submit = await (await PostAsync(Philanthropy, replacement.ReplacementReceiptId, "submit")).Content.ReadFromJsonAsync<ReceiptStatusChangeDto>();
        var cancelPending = await PostAsync(Philanthropy, replacement.ReplacementReceiptId, "cancel", new ReceiptReasonRequest("Annulé par erreur"));

        Assert.Equal(HttpStatusCode.Conflict, cancelDraft.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, cancelPending.StatusCode);
        Assert.DoesNotContain(ReceiptAction.Cancel, submit!.AllowedActions);
        await using var context = factory.CreateDbContext();
        Assert.Equal(
            ReceiptStatus.PendingSupplyApproval,
            await context.Receipts.Where(r => r.Id == replacement.ReplacementReceiptId).Select(r => r.Status).SingleAsync());
    }

    [Fact]
    public async Task IssuedReplacement_CanBeReplacedAgain()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie à remplacer");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");
        var replacement = await (await PostAsync(Philanthropy, receiptId, "replace", new ReceiptReasonRequest("Mauvaise quantité")))
            .Content.ReadFromJsonAsync<ReceiptReplacementDto>();
        await ApproveAsync(replacement!.ReplacementReceiptId);
        var issue = await (await PostAsync(Philanthropy, replacement.ReplacementReceiptId, "issue")).Content.ReadFromJsonAsync<ReceiptStatusChangeDto>();

        var again = await PostAsync(Philanthropy, replacement.ReplacementReceiptId, "replace", new ReceiptReasonRequest("Encore une erreur"));

        Assert.Contains(ReceiptAction.Cancel, issue!.AllowedActions);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task Database_RefusesMovingALineIntoAnIssuedReceipt()
    {
        var issuedId = await CreateValuedReceiptAsync("Boulangerie figée");
        await ApproveAsync(issuedId);
        await PostAsync(Philanthropy, issuedId, "issue");
        await using var context = factory.CreateDbContext();
        var donorId = await context.Receipts.Where(r => r.Id == issuedId).Select(r => r.DonorId).SingleAsync();
        var extra = new FoodItem { DonorId = donorId, Name = "Ajout", Quantity = 1m, Unit = "kg", DonationDate = November3, Quality = "A" };
        context.FoodItems.Add(extra);
        var draft = new Receipt
        {
            DonorId = donorId,
            TotalAmount = 1m,
            Items = [new ReceiptItem { FoodItem = extra, Quantity = 1m, Unit = "kg", UnitPrice = 1m, QualityPercent = 100m }],
        };
        context.Receipts.Add(draft);
        await context.SaveChangesAsync();

        var e = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(
            "UPDATE receipt_items SET receipt_id = @issued WHERE receipt_id = @draft",
            new NpgsqlParameter("issued", issuedId),
            new NpgsqlParameter("draft", draft.Id)));

        Assert.Equal("tr_receipt_items_issued_read_only", e.ConstraintName);
    }

    [Fact]
    public async Task Database_RefusesUncancellingTheLinesOfACancelledReceipt()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie annulée");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");
        await PostAsync(Philanthropy, receiptId, "cancel", new ReceiptReasonRequest("Don en double"));

        await using var context = factory.CreateDbContext();
        var e = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(
            "UPDATE receipt_items SET receipt_cancelled = false WHERE receipt_id = @id",
            new NpgsqlParameter("id", receiptId)));

        Assert.Equal("tr_receipt_items_issued_read_only", e.ConstraintName);
    }

    [Fact]
    public async Task Database_RefusesUncancellingAnIssuedReceipt()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie annulée");
        await ApproveAsync(receiptId);
        await PostAsync(Philanthropy, receiptId, "issue");
        await PostAsync(Philanthropy, receiptId, "cancel", new ReceiptReasonRequest("Don en double"));

        await using var context = factory.CreateDbContext();
        var e = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(
            "UPDATE receipts SET status = 'Issued' WHERE id = @id",
            new NpgsqlParameter("id", receiptId)));

        Assert.Equal("tr_receipts_issued_read_only", e.ConstraintName);
    }

    [Fact]
    public async Task DraftReceipt_CanStillBeChangedAndDeleted()
    {
        var receiptId = await CreateValuedReceiptAsync("Boulangerie en brouillon");

        await using var context = factory.CreateDbContext();
        await context.ReceiptItems.Where(i => i.ReceiptId == receiptId).ExecuteUpdateAsync(i => i.SetProperty(x => x.Quantity, 20m));
        await context.ReceiptItems.Where(i => i.ReceiptId == receiptId).ExecuteDeleteAsync();
        await context.Receipts.Where(r => r.Id == receiptId).ExecuteDeleteAsync();

        Assert.False(await context.Receipts.AnyAsync(r => r.Id == receiptId));
    }

    private async Task<int> LastNumberAsync()
    {
        await using var context = factory.CreateDbContext();
        return await context.ReceiptNumberCounters.Where(c => c.Series == ReceiptNumber.Series).Select(c => c.LastNumber).SingleAsync();
    }

    /// <summary>
    /// Creates a donor with two donated food items matched to the catalog, values them with <see cref="DonationValueService"/>
    /// as the import does, and saves a Draft receipt with those values.
    /// </summary>
    private async Task<Guid> CreateValuedReceiptAsync(string donorName, Action<Donor>? changeDonor = null)
    {
        await using var context = factory.CreateDbContext();
        var donor = TestDonors.Complete(donorName);
        changeDonor?.Invoke(donor);
        var bread = TestCatalogItems.Create("Pain");
        var cheese = TestCatalogItems.Create("Fromage");
        context.Prices.Add(new Price { CatalogItem = bread, UnitPrice = 4.00m, EffectiveDate = November1 });
        context.Prices.Add(new Price { CatalogItem = cheese, UnitPrice = 10.00m, EffectiveDate = November1 });
        var breadDonation = new FoodItem
        {
            Donor = donor, CatalogItem = bread, Name = "Pain de blé", Quantity = 12.50m, Unit = "kg", DonationDate = November3, Quality = "B",
        };
        var cheeseDonation = new FoodItem
        {
            Donor = donor, CatalogItem = cheese, Name = "Fromage cheddar", Quantity = 3m, Unit = "kg", DonationDate = November10, Quality = "A",
        };
        context.FoodItems.AddRange(breadDonation, cheeseDonation);
        await context.SaveChangesAsync();

        var valuation = new DonationValueService(context, new PriceService(context));
        var values = new List<DonationValueDetail>
        {
            await valuation.CalculateAsync(breadDonation.Id),
            await valuation.CalculateAsync(cheeseDonation.Id),
        };

        var receipt = new Receipt
        {
            DonorId = donor.Id,
            TotalAmount = values.Sum(v => v.Value),
            Items = [.. values.Select(v => new ReceiptItem
            {
                FoodItemId = v.FoodItemId,
                Quantity = v.Quantity,
                Unit = v.Unit,
                UnitPrice = v.UnitPrice,
                QualityPercent = v.QualityPercent,
            })],
        };
        context.Receipts.Add(receipt);
        await context.SaveChangesAsync();
        return receipt.Id;
    }

    private async Task ApproveAsync(Guid receiptId, bool alreadySubmitted = false)
    {
        if (!alreadySubmitted)
        {
            Assert.Equal(HttpStatusCode.OK, (await PostAsync(Philanthropy, receiptId, "submit")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(Director, receiptId, "approve-level-1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(Finance, receiptId, "approve-level-2")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(Executive, receiptId, "approve-level-3")).StatusCode);
    }

    private async Task<HttpResponseMessage> PostAsync(Employee employee, Guid receiptId, string action, ReceiptReasonRequest? body = null)
    {
        using var client = CreateClient(employee);
        var url = $"/api/receipts/{receiptId}/{action}";
        return body is null ? await client.PostAsync(url, null) : await client.PostAsJsonAsync(url, body);
    }

    private async Task<HttpResponseMessage> GetPdfAsync(Employee employee, Guid receiptId)
    {
        using var client = CreateClient(employee);
        return await client.GetAsync($"/api/receipts/{receiptId}/pdf");
    }

    private HttpClient CreateClient(Employee employee)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", factory.CreateToken(email: employee.Email, objectId: employee.ObjectId));
        return client;
    }

    private sealed record Employee(string Role, string Name, string ObjectId)
    {
        public string Email => $"{Role.ToLowerInvariant()}.documents@moissonmontreal.org";
    }
}
