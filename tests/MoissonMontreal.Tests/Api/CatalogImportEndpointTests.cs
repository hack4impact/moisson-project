using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MoissonMontreal.Api.Controllers;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class CatalogImportEndpointTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private const string Route = "/api/catalog-items/import";

    // Headers read from the real Business Central item list.
    private static readonly string[] Headers = ["Type", "N°", "Description", "Unité de mesure de base"];

    [Fact]
    public async Task Import_ReturnsUnauthorized_WhenTokenIsMissing()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsync(Route, Form(BuildExport(["Inventaire", "IMP-401", "Poivron", "CA"])));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(RoleCodes.Philanthropy)]
    [InlineData(RoleCodes.SupplyDirector)]
    [InlineData(RoleCodes.Finance)]
    [InlineData(RoleCodes.ExecutiveDirector)]
    public async Task Import_ReturnsForbidden_WhenRoleCannotManageThePriceGrid(string role)
    {
        using var client = await CreateClientAsync(role);

        var response = await client.PostAsync(Route, Form(BuildExport(["Inventaire", $"IMP-403-{role}", "Poivron", "CA"])));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await CountAsync($"IMP-403-{role}"));
    }

    [Fact]
    public async Task Import_CreatesTheItems_AndReturnsTheReport()
    {
        using var client = await CreateClientAsync();
        using var export = BuildExport(
            ["Inventaire", "IMP-LIME", "Citron lime", "CA"],
            ["Inventaire", "IMP-PEPPER", "Poivron", "CA"],
            ["Inventaire", "IMP-PEPPER", "Poivron", "CA"]);

        var response = await client.PostAsync(Route, Form(export));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<CatalogImportReport>();
        Assert.Equal((2, 0, 0), (report!.Created, report.Updated, report.Unchanged));
        Assert.Empty(report.Errors);
        Assert.Equal(1, await CountAsync("IMP-PEPPER"));
    }

    [Fact]
    public async Task Import_SameFileTwice_DoesNotCreateDuplicates()
    {
        using var client = await CreateClientAsync();
        XLCellValue[][] lines = [["Inventaire", "IMP-TWICE-1", "Tomate", "CA"], ["Inventaire", "IMP-TWICE-2", "Brocoli", "CA"]];

        await client.PostAsync(Route, Form(BuildExport(lines)));
        var response = await client.PostAsync(Route, Form(BuildExport(lines)));

        var report = await response.Content.ReadFromJsonAsync<CatalogImportReport>();
        Assert.Equal((0, 0, 2), (report!.Created, report.Updated, report.Unchanged));
        Assert.Equal(1, await CountAsync("IMP-TWICE-1"));
        Assert.Equal(1, await CountAsync("IMP-TWICE-2"));
    }

    [Fact]
    public async Task Import_ReportsTheLinesOfTheReaderAndOfTheImporter_SortedByRow()
    {
        using var client = await CreateClientAsync();
        using var export = BuildExport(
            ["Inventaire", "IMP-MIX-1", "Citron lime", "CA"],
            ["Inventaire", "IMP-MIX-2", "", "CA"],
            ["Service", "", "Livraison", ""],
            ["Inventaire", "IMP-MIX-3", "Brocoli", "CA"]);

        var response = await client.PostAsync(Route, Form(export));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<CatalogImportReport>();
        Assert.Equal(2, report!.Created);
        Assert.Equal(
            [
                new CatalogImportError(3, "IMP-MIX-2", "Name is required."),
                new CatalogImportError(4, "", "The item type is Service, not Inventaire, so it is not a food item."),
            ],
            report.Errors);
    }

    [Fact]
    public async Task Import_ReturnsBadRequest_WhenNoFileIsSent()
    {
        using var client = await CreateClientAsync();

        using var formWithoutFile = new MultipartFormDataContent { { new StringContent("PO DON1"), "note" } };

        var response = await client.PostAsync(Route, formWithoutFile);

        await AssertFileProblemAsync(response, "No file was sent. Send the Business Central export in a form field named file.");
    }

    [Fact]
    public async Task Import_ReturnsBadRequest_WhenTheFileIsNotAnXlsxFile()
    {
        using var client = await CreateClientAsync();
        using var csv = new MemoryStream("Type;N°;Description\nArticle;1000094;Citron lime"u8.ToArray());

        var response = await client.PostAsync(Route, Form(csv, "export.csv"));

        await AssertFileProblemAsync(response, "The file must be an Excel file (.xlsx).");
    }

    [Fact]
    public async Task Import_ReturnsBadRequest_WhenAnXlsxFileIsNotReallyExcel()
    {
        using var client = await CreateClientAsync();
        using var renamed = new MemoryStream("Type;N°;Description\nArticle;1000094;Citron lime"u8.ToArray());

        var response = await client.PostAsync(Route, Form(renamed, "export.xlsx"));

        await AssertFileProblemAsync(response, "The file is not a valid Excel (.xlsx) file.");
    }

    [Fact]
    public async Task Import_ReturnsBadRequest_WhenARequiredColumnIsMissing()
    {
        using var client = await CreateClientAsync();
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Articles");
        sheet.Cell(1, 1).Value = "Type";
        sheet.Cell(1, 2).Value = "Description";
        sheet.Cell(1, 3).Value = "Unité de mesure de base";

        var response = await client.PostAsync(Route, Form(Save(workbook)));

        await AssertFileProblemAsync(response, "The Articles sheet is missing these columns: N°.");
    }

    [Fact]
    public async Task Import_ReturnsBadRequest_WhenTheFileIsTooLarge()
    {
        using var client = await CreateClientAsync();
        using var tooLarge = new MemoryStream(new byte[CatalogImportController.MaxFileBytes + 1]);

        var response = await client.PostAsync(Route, Form(tooLarge));

        await AssertFileProblemAsync(response, "The file is too large. The limit is 10 MB.");
    }

    [Fact]
    public async Task Import_ReturnsConflict_WhenTheSameCodeIsSavedMeanwhile()
    {
        var interceptor = new SameCodeSavedMeanwhile(factory.OwnerConnectionString, "IMP-409");
        await factory.SignInAsAsync(RoleCodes.Admin);
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<MoissonDbContext>(options => options.AddInterceptors(interceptor))));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.CreateToken());

        var response = await client.PostAsync(Route, Form(BuildExport(
            ["Inventaire", "IMP-409", "Poivron", "CA"],
            ["Inventaire", "IMP-409-OTHER", "Citron lime", "CA"])));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Business Central code already used", problem!.Title);
        Assert.Equal(
            "Another catalog item with a Business Central code from this file was saved at the same time. Nothing was imported. Import the file again.",
            problem.Detail);
        Assert.Equal(0, await CountAsync("IMP-409-OTHER"));
    }

    private static async Task AssertFileProblemAsync(HttpResponseMessage response, string expectedDetail)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("The file cannot be imported", problem!.Title);
        Assert.Equal(expectedDetail, problem.Detail);
    }

    private async Task<HttpClient> CreateClientAsync(string role = RoleCodes.Admin)
    {
        await factory.SignInAsAsync(role);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.CreateToken());
        return client;
    }

    private static MultipartFormDataContent Form(Stream file, string fileName = "export.xlsx")
    {
        var content = new StreamContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        return new MultipartFormDataContent { { content, "file", fileName } };
    }

    private static MemoryStream BuildExport(params XLCellValue[][] lines)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Articles");
        for (var column = 0; column < Headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = Headers[column];
        }

        for (var i = 0; i < lines.Length; i++)
        {
            for (var column = 0; column < lines[i].Length; column++)
            {
                sheet.Cell(i + 2, column + 1).Value = lines[i][column];
            }
        }

        return Save(workbook);
    }

    private static MemoryStream Save(XLWorkbook workbook)
    {
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }

    private async Task<int> CountAsync(string code)
    {
        await using var context = new MoissonDbContext(
            new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(factory.OwnerConnectionString).Options);
        return await context.CatalogItems.CountAsync(item => item.BusinessCentralCode == code);
    }
}
