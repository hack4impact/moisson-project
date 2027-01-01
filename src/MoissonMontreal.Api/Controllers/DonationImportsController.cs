using System.Linq.Expressions;
using System.Security.Cryptography;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Catalog;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Api.Donations;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// Imports the donations exported from Business Central, and shows the history of the imports.
/// </summary>
/// <param name="importer">Service that turns a file into donations.</param>
/// <param name="db">Database context of the request.</param>
[ApiController]
[Route("api/donation-imports")]
[Authorize(Policy = Permissions.ManageDonations)]
public class DonationImportsController(DonationImporter importer, MoissonDbContext db) : ControllerBase
{
    /// <summary>
    /// Largest file accepted, in bytes (10 MB).
    /// </summary>
    public const long MaxFileBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Most rows a request can ask for in one page.
    /// </summary>
    public const int MaxPageSize = 100;

    private const long MaxRequestBytes = MaxFileBytes + 1024 * 1024;

    private const string ExcelExtension = ".xlsx";

    private static readonly Expression<Func<DonationImport, DonationImportDto>> AsDto = i => new DonationImportDto(
        i.Id,
        i.FileName,
        i.DocumentNumber,
        i.DonorCode,
        i.Donor == null ? null : i.Donor.Name,
        i.DonationDate,
        i.Status,
        i.RowsRead,
        i.RowsImported,
        i.RowsRejected,
        i.RowsAlreadyImported,
        i.TotalValue,
        i.ImportedBy.DisplayName,
        i.ImportedAt);

    /// <summary>
    /// Imports an Excel file. The valid rows become donations and the others are reported. Answers 409 when the same file was
    /// already imported and the import is not confirmed.
    /// </summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<ActionResult<DonationImportReport>> Import(
        IFormFile? file,
        [FromForm] string? donorCode,
        [FromForm] string? documentNumber,
        [FromForm] DateOnly? donationDate,
        [FromForm] bool confirmDuplicate,
        [FromForm] string? defaultQuality,
        CancellationToken cancellationToken)
    {
        var fieldErrors = CheckFields(donorCode, documentNumber, donationDate);
        if (!string.IsNullOrWhiteSpace(defaultQuality) && !BusinessCentralQuality.TryGetQualityClass(defaultQuality, out _))
        {
            fieldErrors[nameof(defaultQuality)] = [$"The quality must be one of {string.Join(", ", BusinessCentralQuality.KnownValues)}."];
        }

        if (fieldErrors.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(fieldErrors));
        }

        if (file is null || file.Length == 0)
        {
            return FileProblem("No file was sent, or the file is empty. Send the Business Central export in a form field named file.");
        }

        if (file.Length > MaxFileBytes)
        {
            return FileProblem($"The file is too large. The limit is {MaxFileBytes / (1024 * 1024)} MB.");
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ExcelExtension, StringComparison.OrdinalIgnoreCase))
        {
            return FileProblem($"The file must be an Excel file ({ExcelExtension}).");
        }

        using var content = new MemoryStream();
        await using (var upload = file.OpenReadStream())
        {
            await upload.CopyToAsync(content, cancellationToken);
        }

        var checksum = Convert.ToHexStringLower(SHA256.HashData(content.GetBuffer().AsSpan(0, (int)content.Length)));
        content.Position = 0;

        DonationExport export;
        try
        {
            export = DonationExportReader.Read(content, string.IsNullOrWhiteSpace(defaultQuality) ? null : defaultQuality.Trim());
        }
        catch (BusinessCentralExportException exception)
        {
            return FileProblem(exception.Message);
        }

        if (export.RowsRead == 0)
        {
            return FileProblem($"The {DonationExportReader.SheetName} sheet has no donation line.");
        }

        var request = new DonationImportRequest(
            Path.GetFileName(file.FileName),
            checksum,
            documentNumber!,
            donorCode!,
            donationDate!.Value,
            confirmDuplicate,
            export);

        DonationImport import;
        try
        {
            import = await importer.ImportAsync(request, User, cancellationToken);
        }
        catch (DuplicateDonationImportException exception)
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "This file was already imported",
                Detail = exception.Message,
            };
            problem.Extensions["previousImportId"] = exception.PreviousImportId;
            problem.Extensions["importedAt"] = exception.ImportedAt;
            problem.Extensions["importedBy"] = exception.ImportedBy;
            return Conflict(problem);
        }
        catch (ConcurrentDonationImportException exception)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Lines imported at the same time",
                Detail = exception.Message,
            });
        }

        var report = await FindReportAsync(import.Id, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = import.Id }, report);
    }

    /// <summary>
    /// Lists the imports, newest first.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<DonationImportDto>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (PageProblem(page, pageSize) is { } problem)
        {
            return problem;
        }

        var imports = db.DonationImports.OrderByDescending(i => i.ImportedAt).ThenBy(i => i.Id);
        return Page(
            await imports.Skip((page - 1) * pageSize).Take(pageSize).Select(AsDto).ToListAsync(cancellationToken),
            page,
            pageSize,
            await imports.CountAsync(cancellationToken));
    }

    /// <summary>
    /// Returns an import with the items and donors that are not recognized.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DonationImportReport>> Get(Guid id, CancellationToken cancellationToken) =>
        await FindReportAsync(id, cancellationToken) is { } report ? report : NotFound();

    /// <summary>
    /// Lists the rejected rows of an import, in the order of the file.
    /// </summary>
    [HttpGet("{id:guid}/errors")]
    public async Task<ActionResult<PagedResult<DonationImportErrorDto>>> Errors(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        if (PageProblem(page, pageSize) is { } problem)
        {
            return problem;
        }

        if (!await db.DonationImports.AnyAsync(i => i.Id == id, cancellationToken))
        {
            return NotFound();
        }

        var errors = db.DonationImportErrors.Where(e => e.DonationImportId == id).OrderBy(e => e.RowNumber).ThenBy(e => e.Id);
        return Page(
            await errors
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(e => new DonationImportErrorDto(e.RowNumber, e.Code, e.Message, e.BusinessCentralCode, e.Description, e.Unit))
                .ToListAsync(cancellationToken),
            page,
            pageSize,
            await errors.CountAsync(cancellationToken));
    }

    /// <summary>
    /// Lists the donations created by an import.
    /// </summary>
    [HttpGet("{id:guid}/lines")]
    public async Task<ActionResult<PagedResult<DonationImportLineDto>>> Lines(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        if (PageProblem(page, pageSize) is { } problem)
        {
            return problem;
        }

        if (!await db.DonationImports.AnyAsync(i => i.Id == id, cancellationToken))
        {
            return NotFound();
        }

        var lines = db.FoodItems.Where(f => f.DonationImportId == id).OrderBy(f => f.SourceKey);
        return Page(
            await lines
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(f => new DonationImportLineDto(
                    f.SourceKey!, f.BusinessCentralCode, f.Name, f.Quantity, f.Unit, f.Quality, f.QualityPercent, f.UnitPrice, f.PriceEffectiveDate, f.Value))
                .ToListAsync(cancellationToken),
            page,
            pageSize,
            await lines.CountAsync(cancellationToken));
    }

    private async Task<DonationImportReport?> FindReportAsync(Guid id, CancellationToken cancellationToken)
    {
        var import = await db.DonationImports.Where(i => i.Id == id).Select(AsDto).SingleOrDefaultAsync(cancellationToken);
        if (import is null)
        {
            return null;
        }

        var unmapped = await db.DonationImportErrors
            .Where(e => e.DonationImportId == id && e.Code == DonationImportErrorCode.UnmappedItem && e.BusinessCentralCode != null)
            .Select(e => e.BusinessCentralCode!)
            .Distinct()
            .OrderBy(code => code)
            .ToListAsync(cancellationToken);
        var unknownDonors = await db.DonationImportErrors.AnyAsync(e => e.DonationImportId == id && e.Code == DonationImportErrorCode.UnknownDonor, cancellationToken)
            ? [import.DonorCode]
            : new List<string>();

        return new DonationImportReport(import, unmapped, unknownDonors);
    }

    private static Dictionary<string, string[]> CheckFields(string? donorCode, string? documentNumber, DateOnly? donationDate)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(donorCode))
        {
            errors["donorCode"] = ["The Business Central code of the donor is required."];
        }
        else if (donorCode.Trim().Length > DonationImport.DonorCodeMaxLength)
        {
            errors["donorCode"] = [$"The donor code must be {DonationImport.DonorCodeMaxLength} characters or fewer."];
        }

        if (string.IsNullOrWhiteSpace(documentNumber))
        {
            errors["documentNumber"] = ["The Business Central document number, such as COMA-000295, is required."];
        }
        else if (documentNumber.Trim().Length > DonationImport.DocumentNumberMaxLength)
        {
            errors["documentNumber"] = [$"The document number must be {DonationImport.DocumentNumberMaxLength} characters or fewer."];
        }

        if (donationDate is null)
        {
            errors["donationDate"] = ["The donation date is required, in the format yyyy-MM-dd."];
        }

        return errors;
    }

    private static PagedResult<T> Page<T>(IReadOnlyList<T> items, int page, int pageSize, int totalCount) =>
        new(items, page, pageSize, totalCount, (totalCount + pageSize - 1) / pageSize);

    private BadRequestObjectResult? PageProblem(int page, int pageSize) =>
        page < 1 || pageSize < 1 || pageSize > MaxPageSize
            ? BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid page",
                Detail = $"page must be 1 or more, and pageSize between 1 and {MaxPageSize}.",
            })
            : null;

    private BadRequestObjectResult FileProblem(string detail) => BadRequest(new ProblemDetails
    {
        Status = StatusCodes.Status400BadRequest,
        Title = "The file cannot be imported",
        Detail = detail,
    });
}
