using Azure.Monitor.OpenTelemetry.AspNetCore;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;
using MoissonMontreal.Api.Accounts;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Api.Donations;
using MoissonMontreal.Api.Authorization;
using MoissonMontreal.Api.Catalog;
using MoissonMontreal.Api.Pricing;
using MoissonMontreal.Api.Receipts;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Receipts;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Moisson")
    ?? throw new InvalidOperationException(
        "La chaîne de connexion 'Moisson' est absente. Définissez ConnectionStrings__Moisson " +
        "ou utilisez 'dotnet user-secrets'.");

// Sends the logs, the errors and the response times to Application Insights. Nothing is sent without this setting,
// so a developer's machine and the tests stay offline.
if (!string.IsNullOrWhiteSpace(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
{
    builder.Services.AddOpenTelemetry().UseAzureMonitor();
}

// Add services to the container.
builder.Services.AddDbContext<MoissonDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddHealthChecks()
    .AddDbContextCheck<MoissonDbContext>("database");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));

builder.Services.Configure<JwtBearerOptions>(
    JwtBearerDefaults.AuthenticationScheme,
    options => options.MapInboundClaims = false);

// A valid Microsoft token is not enough: the employee must also have an active account in the users table,
// so a deactivated or never-added account is refused on every route, not only on routes with a permission.
var accessAsUserPolicy = new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .RequireScope("access_as_user")
    .AddRequirements(new PermissionRequirement(RoleCodes.All))
    .Build();

builder.Services.AddAuthorizationBuilder()
    .SetDefaultPolicy(accessAsUserPolicy)
    .SetFallbackPolicy(accessAsUserPolicy)
    .AddPermissionPolicies();

builder.Services.AddScoped<UserLookupService>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddScoped<PriceService>();
builder.Services.AddScoped<CatalogImporter>();
builder.Services.AddScoped<BcItemMappingService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<DonationValueService>();
builder.Services.AddScoped<ReceiptStatusService>();
builder.Services.AddScoped<ReceiptDraftService>();
builder.Services.AddScoped<ReceiptQueries>();
builder.Services.AddScoped<DonationImporter>();
builder.Services.AddScoped<ReceiptDocumentService>();
builder.Services.Configure<ReceiptIssuer>(builder.Configuration.GetSection(ReceiptIssuer.SectionName));

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// "MoissonMontreal.Api migrate" updates the database, then stops. The deployment runs it before the new version starts.
if (args is ["migrate", ..])
{
    await using var scope = app.Services.CreateAsyncScope();
    await DatabaseSetup.RunAsync(
        scope.ServiceProvider.GetRequiredService<MoissonDbContext>(), app.Configuration[DatabaseSetup.FirstAdminEmailSetting]);
    return;
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

// Health probes call /health over plain HTTP, so it must not be redirected.
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/health"),
    branch => branch.UseHttpsRedirection());

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapHealthChecks("/health").AllowAnonymous();

app.Run();
