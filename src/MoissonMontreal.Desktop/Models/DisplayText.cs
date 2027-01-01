using System;
using System.Globalization;
using System.Linq;
using Avalonia.Data.Converters;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Desktop.Models;

/// <summary>
/// Writes amounts, weights, dates and codes the way the screens show them, in Canadian French.
/// </summary>
public static class DisplayText
{
    /// <summary>
    /// Shown in place of a value that does not exist.
    /// </summary>
    public const string None = "-";

    /// <summary>
    /// Culture of every text of the app.
    /// </summary>
    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("fr-CA");

    /// <summary>
    /// Shows the name of a role from its code, for the bindings.
    /// </summary>
    public static IValueConverter RoleName { get; } = new FuncValueConverter<string?, string>(Role);

    /// <summary>
    /// Shows the name of a donor type from its code, for the bindings.
    /// </summary>
    public static IValueConverter DonorTypeName { get; } = new FuncValueConverter<string?, string>(DonorType);

    /// <summary>
    /// Shows how to reach a donor, on one line, for the bindings.
    /// </summary>
    public static IValueConverter DonorContact { get; } = new FuncValueConverter<DonorSummaryDto?, string>(Contact);

    /// <summary>
    /// Writes how to reach a donor: address, city, phone, contact person and email, without the missing ones.
    /// </summary>
    /// <param name="donor">Donor of the list.</param>
    /// <returns>The parts that exist, or a message when there is none.</returns>
    public static string Contact(DonorSummaryDto? donor)
    {
        string?[] parts = [donor?.Address, donor?.City, donor?.Phone, donor?.ContactPerson, donor?.Email];
        var text = string.Join(", ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
        return text.Length == 0 ? "Aucune coordonnée" : text;
    }

    /// <summary>
    /// Writes an amount in dollars, such as <c>1 240,00 $</c>.
    /// </summary>
    /// <param name="amount">Amount in Canadian dollars.</param>
    /// <returns>The amount, with two decimals.</returns>
    public static string Money(decimal amount) => amount.ToString("N2", Culture) + "\u00A0$";

    /// <summary>
    /// Writes a weight, such as <c>1 450 kg</c>.
    /// </summary>
    /// <param name="kilograms">Weight in kilograms.</param>
    /// <returns>The weight, with its decimals only when it has some.</returns>
    public static string Weight(decimal kilograms) => kilograms.ToString("#,0.##", Culture) + "\u00A0kg";

    /// <summary>
    /// Price of one kilogram: like an amount, with up to 4 decimals when the price has them.
    /// </summary>
    /// <param name="price">Price.</param>
    public static string UnitPrice(decimal price) => price.ToString("#,0.00##", Culture) + "\u00A0$";

    /// <summary>
    /// Date and time on this computer, such as 3 déc. 2026 à 14:05.
    /// </summary>
    /// <param name="moment">Date and time.</param>
    public static string DateTime(DateTimeOffset moment) => moment.ToLocalTime().ToString("d MMM yyyy 'à' HH:mm", Culture);

    /// <summary>
    /// Reads a number typed with a comma or a dot. Spaces are ignored.
    /// </summary>
    /// <param name="text">Text typed.</param>
    /// <param name="number">The number.</param>
    /// <returns><c>false</c> when the text is not a positive number or zero.</returns>
    public static bool TryReadNumber(string? text, out decimal number) => decimal.TryParse(
        string.Concat((text ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out number);

    /// <summary>
    /// Writes a percentage, such as <c>60 %</c>.
    /// </summary>
    /// <param name="percent">Percentage, from 0 to 100.</param>
    /// <returns>The percentage.</returns>
    public static string Percent(decimal percent) => percent.ToString("0.##", Culture) + "\u00A0%";

    /// <summary>
    /// Writes the change between two prices, such as <c>+5,4 %</c>.
    /// </summary>
    /// <param name="before">Older price.</param>
    /// <param name="after">Newer price.</param>
    /// <returns>The change, or <see cref="None"/> when the older price is zero.</returns>
    public static string Change(decimal before, decimal after) => before == 0
        ? None
        : ((after - before) / before * 100).ToString("+0.0;-0.0;0.0", Culture) + "\u00A0%";

    /// <summary>
    /// Writes a date, such as <c>24 nov. 2026</c>.
    /// </summary>
    /// <param name="date">Date to write.</param>
    /// <returns>The date.</returns>
    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", Culture);

    /// <summary>
    /// Tells whether a text contains a search, without regard to case or accents.
    /// </summary>
    /// <param name="text">Text searched, or null.</param>
    /// <param name="search">Words to find. An empty search matches everything.</param>
    /// <returns><c>true</c> when the text contains the search.</returns>
    public static bool Contains(string? text, string search) => search.Length == 0
        || (text is not null && Culture.CompareInfo.IndexOf(
            text, search, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);

    /// <summary>
    /// Gives the French name of a role.
    /// </summary>
    /// <param name="code">Code of the role, one of <see cref="RoleCodes"/>.</param>
    /// <returns>The name, or the code itself when it is unknown.</returns>
    public static string Role(string? code) => code switch
    {
        RoleCodes.Philanthropy => "Philanthropie",
        RoleCodes.SupplyDirector => "Direction de l'approvisionnement",
        RoleCodes.Finance => "Finances",
        RoleCodes.ExecutiveDirector => "Direction générale",
        RoleCodes.Admin => "Administration",
        _ => code ?? string.Empty,
    };

    /// <summary>
    /// Gives the French name of a donor type.
    /// </summary>
    /// <param name="code">Code of the type, one of <see cref="DonorTypes"/>.</param>
    /// <returns>The name, or the code itself when it is unknown.</returns>
    public static string DonorType(string? code) => code switch
    {
        DonorTypes.Individual => "Particulier",
        DonorTypes.Organization => "Entreprise ou organisme",
        _ => code ?? string.Empty,
    };
}
