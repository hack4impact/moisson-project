using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting.WindowsServices;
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

// Each computer runs the API as a Windows service, which starts in the folder of Windows instead of its own.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() || args is ["configure", ..] ? AppContext.BaseDirectory : null,
});
builder.Services.AddWindowsService(options => options.ServiceName = "MoissonMontreal");

// Add services to the container.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordStore>(new WindowsPasswordStore(
    Environment.ExpandEnvironmentVariables(builder.Configuration[DatabaseConnection.PasswordFileSetting] ?? "")));
builder.Services.AddSingleton<DatabaseConnection>();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<ComputerConnector>();
builder.Services.AddSingleton<DatabaseGate>();
builder.Services.AddDbContext<MoissonDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<DatabaseConnection>().ConnectionString));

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

// Without a connection string, the API must not start.
var connection = app.Services.GetRequiredService<DatabaseConnection>();

// "MoissonMontreal.Api configure" saves the password of the database on this computer, then stops.
if (args is ["configure", ..])
{
    return await ConfigureCommand.RunAsync(connection);
}

// "MoissonMontreal.Api migrate" updates the database, then stops. It runs before the computers get the new version.
if (args is ["migrate", ..])
{
    await using var scope = app.Services.CreateAsyncScope();
    var signatureFile = app.Configuration[DatabaseSetup.SignatureFileSetting];
    await DatabaseSetup.RunAsync(
        scope.ServiceProvider.GetRequiredService<MoissonDbContext>(), app.Configuration[DatabaseSetup.FirstAdminEmailSetting],
        app.Configuration[DatabaseSetup.ApplicationPasswordSetting],
        string.IsNullOrEmpty(signatureFile) ? null : await File.ReadAllBytesAsync(signatureFile));
    return 0;
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

// No HTTPS: the API only listens on the computer itself, so nothing goes through the network.
app.UseAuthentication();
app.Use((context, next) => context.RequestServices.GetRequiredService<DatabaseGate>().InvokeAsync(context, next));
app.UseAuthorization();

app.MapControllers();

app.MapHealthChecks("/health").AllowAnonymous();

app.Run();
return 0;
