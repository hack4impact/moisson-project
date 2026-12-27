using System;
using System.IO;
using Avalonia.Platform;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// Page shown in the browser once the employee is done with Microsoft, in the colors of the app.
/// It is a single document: the browser cannot ask the app for another file.
/// </summary>
public static class SignInPage
{
    /// <summary>
    /// Page shown when Microsoft accepted the sign-in.
    /// </summary>
    /// <returns>HTML of the page.</returns>
    public static string Success() => Page(
        "Connexion réussie",
        "Vous pouvez fermer cet onglet et revenir à l'application.",
        "#237A22",
        "#D9F0D8",
        "M7 12.5l3.5 3.5L17 9");

    /// <summary>
    /// Page shown when the sign-in was cancelled or refused. The app explains why.
    /// </summary>
    /// <returns>HTML of the page, with doubled braces because MSAL passes it to <see cref="string.Format(string, object[])"/>.</returns>
    public static string Failure() => Page(
        "La connexion n'a pas abouti",
        "Fermez cet onglet, puis réessayez dans l'application.",
        "#B33000",
        "#FFE3D6",
        "M8 8l8 8M16 8l-8 8").Replace("{", "{{").Replace("}", "}}");

    /// <summary>
    /// Builds a page.
    /// </summary>
    private static string Page(string title, string text, string color, string background, string icon) => $$"""
        <!DOCTYPE html>
        <html lang="fr">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{{title}} - Moisson Montréal</title>
        <style>
        * { box-sizing: border-box; margin: 0; }
        body { min-height: 100vh; display: grid; place-items: center; padding: 24px; background: #DCE7CE; color: #1F2A1F;
               font: 16px/1.5 "Nunito Sans", "Segoe UI", system-ui, sans-serif; }
        main { width: 100%; max-width: 440px; padding: 40px 36px; text-align: center; background: #FFFFFF; border: 1px solid #92A193; border-radius: 12px; }
        img { height: 60px; max-width: 100%; }
        svg { display: block; width: 64px; height: 64px; margin: 32px auto 16px; border-radius: 50%; background: {{background}}; }
        h1 { font-size: 24px; line-height: 1.3; }
        p { margin-top: 8px; color: #5E6B5E; text-wrap: balance; }
        </style>
        </head>
        <body>
        <main>
        <img src="data:image/png;base64,{{Logo()}}" alt="Moisson Montréal">
        <svg viewBox="0 0 24 24" fill="none" stroke="{{color}}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="{{icon}}"/></svg>
        <h1>{{title}}</h1>
        <p>{{text}}</p>
        </main>
        <script>history.replaceState(null, "", "/"); // Takes the sign-in code out of the address bar.</script>
        </body>
        </html>
        """;

    /// <summary>
    /// Reads the logo of the app.
    /// </summary>
    private static string Logo()
    {
        using var logo = AssetLoader.Open(new Uri("avares://MoissonMontreal.Desktop/Assets/moisson-montreal.png"));
        using var copy = new MemoryStream();
        logo.CopyTo(copy);
        return Convert.ToBase64String(copy.ToArray());
    }
}
