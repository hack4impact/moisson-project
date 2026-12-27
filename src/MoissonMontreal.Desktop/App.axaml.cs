using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MoissonMontreal.Desktop.Design;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;
using MoissonMontreal.Desktop.ViewModels;
using MoissonMontreal.Desktop.Views;


namespace MoissonMontreal.Desktop;

/// <summary>
/// Entry point of the Avalonia application: reads the configuration, sets up the services and opens the main window.
/// </summary>
public partial class App : Application
{
    /// <summary>
    /// Command-line argument that opens the component showcase instead of the app, without signing in:
    /// <c>dotnet run --project src/MoissonMontreal.Desktop -- --components</c>.
    /// </summary>
    public const string ComponentsArgument = "--components";

    /// <summary>
    /// Command-line argument that opens the app with made-up data, without the API and without a password:
    /// <c>dotnet run --project src/MoissonMontreal.Desktop -- --demo</c>.
    /// </summary>
    public const string DemoArgument = "--demo";

    /// <summary>
    /// Loads the application's XAML (styles and resources).
    /// </summary>
    public override void Initialize()
    {
        // The app is in French whatever the language of Windows, including the date pickers.
        CultureInfo.CurrentCulture = DisplayText.Culture;
        CultureInfo.CurrentUICulture = DisplayText.Culture;
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>
    /// Runs once Avalonia is ready: reads <c>appsettings.json</c>, registers the services and opens the main window.
    /// With <see cref="ComponentsArgument"/>, opens the component showcase instead, and with <see cref="DemoArgument"/>, the demonstration.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when <c>appsettings.json</c> is missing, 
    /// when <c>Api:BaseUrl</c> is missing or invalid, or when a value in the AzureAd section is missing.</exception>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { Args: { } args } showcase
            && args.Contains(ComponentsArgument))
        {
            showcase.MainWindow = new Window
            {
                Title = "Moisson Montréal components",
                Width = 1100,
                Height = 800,
                Content = new ComponentsView { DataContext = new ComponentsViewModel() },
            };
        }
        else if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { Args: { } demoArgs } demo
            && demoArgs.Contains(DemoArgument))
        {
            demo.MainWindow = new MainWindow { DataContext = DesignData.CreateMain(new FileService(() => demo.MainWindow)) };
        }
        else if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true)
                .Build();

            var apiBaseUrl = configuration["Api:BaseUrl"]
                ?? throw new InvalidOperationException(
                    $"Missing 'Api:BaseUrl': check that appsettings.json exists in '{AppContext.BaseDirectory}' and contains it.");

            // HttpClient drops the last path segment of a base address without a trailing "/".
            if (!apiBaseUrl.EndsWith("/"))
            {
                apiBaseUrl += "/";
            }

            if (!Uri.TryCreate(apiBaseUrl, UriKind.Absolute, out var apiBaseUri)
                || (apiBaseUri.Scheme != Uri.UriSchemeHttp && apiBaseUri.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException($"Invalid 'Api:BaseUrl' in appsettings.json: '{apiBaseUrl}'. It must be a full URL starting with http:// or https://.");
            }

            var services = new ServiceCollection();

            var authSettings = new AuthSettings(
                TenantId: GetRequiredSetting(configuration, "AzureAd:TenantId"),
                ClientId: GetRequiredSetting(configuration, "AzureAd:ClientId"),
                RedirectUri: GetRequiredSetting(configuration, "AzureAd:RedirectUri"),
                Scope: GetRequiredSetting(configuration, "AzureAd:Scope"));
            services.AddSingleton(authSettings);
            services.AddSingleton<IAuthService, AuthService>();

            services.AddTransient<AuthorizationHeaderHandler>();
            services.AddHttpClient<IApiClient, ApiClient>(client =>
            {
                client.BaseAddress = apiBaseUri;
                // Long enough for the server to start when nobody used it for a while.
                client.Timeout = TimeSpan.FromSeconds(60);
            })
            .AddHttpMessageHandler<AuthorizationHeaderHandler>();
            services.AddSingleton<Func<IApiClient>>(sp => () => sp.GetRequiredService<IApiClient>());
            services.AddSingleton<IFileService>(new FileService(() => desktop.MainWindow));
            services.AddSingleton(sp => new MainViewModel(
                sp.GetRequiredService<Func<IApiClient>>(), sp.GetRequiredService<IAuthService>(), sp.GetRequiredService<IFileService>()));
            FileService.DeleteOpenedFiles();
            desktop.Exit += (_, _) => FileService.DeleteOpenedFiles();

            var serviceProvider = services.BuildServiceProvider();

            desktop.MainWindow = new MainWindow
            {
                DataContext = serviceProvider.GetRequiredService<MainViewModel>(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Reads a required value from the configuration.
    /// </summary>
    /// <param name="configuration">Configuration loaded from <c>appsettings.json</c>.</param>
    /// <param name="key">Key of the value, for example <c>AzureAd:ClientId</c>.</param>
    /// <returns>The value, never empty.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the value is missing or empty.</exception>
    private static string GetRequiredSetting(IConfiguration configuration, string key)
    {
        var value = configuration[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Missing '{key}': check that appsettings.json in '{AppContext.BaseDirectory}' contains it.");
        }
        return value;
    }
}