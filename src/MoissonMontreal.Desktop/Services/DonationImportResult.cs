using System;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// How a request to import a Business Central file ended.
/// </summary>
public enum DonationImportOutcome
{
    /// <summary>
    /// The API recorded the import. The report is in <see cref="DonationImportResult.Report"/>.
    /// </summary>
    Imported,

    /// <summary>
    /// The same file was already imported (409). The import can be sent again with the confirmation.
    /// </summary>
    AlreadyImported,

    /// <summary>
    /// The API refused the file or a field (400), or another request failed. The reason is in <see cref="DonationImportResult.Problem"/>.
    /// </summary>
    Refused,
}

/// <summary>
/// Answer of the API to a request to import a Business Central file.
/// </summary>
/// <param name="Outcome">What happened to the request.</param>
/// <param name="Report">Report of the import, when it was recorded.</param>
/// <param name="PreviousImportedAt">When the same file was first imported, for <see cref="DonationImportOutcome.AlreadyImported"/>.</param>
/// <param name="PreviousImportedBy">Who first imported the same file, for <see cref="DonationImportOutcome.AlreadyImported"/>.</param>
/// <param name="Problem">Message of the API in English, kept as is so the screen can translate it.</param>
/// <param name="StatusCode">HTTP status of the answer, or null when the API could not be reached.</param>
public record DonationImportResult(
    DonationImportOutcome Outcome,
    DonationImportReport? Report,
    DateTimeOffset? PreviousImportedAt,
    string? PreviousImportedBy,
    string? Problem,
    int? StatusCode);
