using Microsoft.AspNetCore.Hosting;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Tests.Fixtures;

/// <summary>
/// Organization settings used by the tests. They are made up: the real values come from Moisson Montréal.
/// </summary>
public static class TestReceiptIssuer
{
    public const string LegalName = "Organisme Test Montréal";
    public const string Address = "1234, rue de l'Église";
    public const string City = "Montréal";
    public const string Province = "QC";
    public const string PostalCode = "H1A 1A1";
    public const string RegistrationNumber = "123456789 RR 0001";
    public const string PlaceOfIssue = "Montréal (Québec)";
    public const string SignatoryName = "Hélène Côté";
    public const string SignatoryTitle = "Directrice des finances";

    /// <summary>
    /// PNG image used as the signature: two dark blue points.
    /// </summary>
    public static byte[] Signature { get; } = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAIAAAB7QOjdAAAADUlEQVR4nGOQ0KoAIgAEXQF1dNTWWAAAAABJRU5ErkJggg==");

    /// <summary>
    /// Another PNG image, for a change of signatory: two red points.
    /// </summary>
    public static byte[] OtherSignature { get; } = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAIAAAB7QOjdAAAADUlEQVR4nGM4ISICRAAH/wHhuRFZGAAAAABJRU5ErkJggg==");

    public static ReceiptIssuer Create() => new()
    {
        LegalName = LegalName,
        Address = Address,
        City = City,
        Province = Province,
        PostalCode = PostalCode,
        RegistrationNumber = RegistrationNumber,
        PlaceOfIssue = PlaceOfIssue,
        SignatoryName = SignatoryName,
        SignatoryTitle = SignatoryTitle,
    };

    /// <summary>
    /// Gives the API host the test organization settings.
    /// </summary>
    public static void Apply(IWebHostBuilder builder)
    {
        var issuer = Create();
        builder.UseSetting($"{ReceiptIssuer.SectionName}:{nameof(ReceiptIssuer.LegalName)}", issuer.LegalName);
        builder.UseSetting($"{ReceiptIssuer.SectionName}:{nameof(ReceiptIssuer.Address)}", issuer.Address);
        builder.UseSetting($"{ReceiptIssuer.SectionName}:{nameof(ReceiptIssuer.City)}", issuer.City);
        builder.UseSetting($"{ReceiptIssuer.SectionName}:{nameof(ReceiptIssuer.Province)}", issuer.Province);
        builder.UseSetting($"{ReceiptIssuer.SectionName}:{nameof(ReceiptIssuer.PostalCode)}", issuer.PostalCode);
        builder.UseSetting($"{ReceiptIssuer.SectionName}:{nameof(ReceiptIssuer.RegistrationNumber)}", issuer.RegistrationNumber);
        builder.UseSetting($"{ReceiptIssuer.SectionName}:{nameof(ReceiptIssuer.PlaceOfIssue)}", issuer.PlaceOfIssue);
        builder.UseSetting($"{ReceiptIssuer.SectionName}:{nameof(ReceiptIssuer.SignatoryName)}", issuer.SignatoryName);
        builder.UseSetting($"{ReceiptIssuer.SectionName}:{nameof(ReceiptIssuer.SignatoryTitle)}", issuer.SignatoryTitle);
    }
}
