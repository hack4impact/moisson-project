using MoissonMontreal.Api.Receipts;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Api.Data.Configurations;
using MoissonMontreal.Api.Donors;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Donors;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using Npgsql;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// Lists, searches, creates, shows and edits donor profiles.
/// Any signed-in employee can list and view donors. Creating and editing a donor requires <see cref="Permissions.ManageDonors"/>.
/// </summary>
/// <param name="db">Database context of the request.</param>
/// <param name="receipts">Service that reads the receipts of a donor.</param>
[ApiController]
[Route("api/donors")]
public class DonorsController(MoissonDbContext db, ReceiptQueries receipts) : ControllerBase
{
    /// <summary>
    /// Number of donors in a page when the request does not give one.
    /// </summary>
    public const int DefaultPageSize = 25;

    /// <summary>
    /// Largest number of donors in a page. A larger page size is lowered to this one.
    /// </summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Sort orders accepted by the list: by name or by date added, a leading minus sign meaning descending.
    /// </summary>
    public static IReadOnlyList<string> Sorts { get; } = ["name", "-name", "createdAt", "-createdAt"];

    private static readonly Expression<Func<Donor, DonorSummaryDto>> AsSummary = donor => new DonorSummaryDto(
        donor.Id,
        donor.Name,
        donor.Type,
        donor.City,
        donor.BusinessCentralCode,
        donor.IsActive,
        donor.Address,
        donor.Phone,
        donor.ContactPerson,
        donor.Email);

    private static readonly Expression<Func<Donor, DonorDto>> AsDto = donor => new DonorDto(
        donor.Id,
        donor.Name,
        donor.Type,
        donor.Address,
        donor.City,
        donor.Province,
        donor.PostalCode,
        donor.ContactPerson,
        donor.Email,
        donor.Phone,
        donor.Notes,
        donor.BusinessCentralCode,
        donor.CreatedAt,
        donor.UpdatedAt,
        donor.Version);

    private static readonly Func<Donor, DonorDto> ToDto = AsDto.Compile();

    /// <summary>
    /// Returns one page of donors, searched by name and sorted. Deactivated donors are left out unless asked for.
    /// A page past the end returns no donors, with the totals of the whole list.
    /// </summary>
    /// <param name="q">Words to search in the name, in any order, without regard to case or accents. Every word must match.</param>
    /// <param name="page">Number of the page, starting at 1.</param>
    /// <param name="pageSize">Number of donors in a page, lowered to <see cref="MaxPageSize"/> when larger.</param>
    /// <param name="sort">One of <see cref="Sorts"/>. By name when not given.</param>
    /// <param name="includeInactive"><c>true</c> to also list deactivated donors.</param>
    /// <param name="cancellationToken">Stops the query when the request is cancelled.</param>
    [HttpGet]
    public async Task<ActionResult<PagedResult<DonorSummaryDto>>> List(
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? sort = null,
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        sort ??= Sorts[0];
        var errors = new Dictionary<string, string[]>();
        if (page < 1)
        {
            errors[nameof(page)] = ["page must be 1 or more."];
        }

        if (pageSize < 1)
        {
            errors[nameof(pageSize)] = ["pageSize must be 1 or more."];
        }

        if (!Sorts.Contains(sort))
        {
            errors[nameof(sort)] = [$"sort must be one of: {string.Join(", ", Sorts)}."];
        }

        if (errors.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(errors));
        }

        pageSize = Math.Min(pageSize, MaxPageSize);
        var query = db.Donors.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(donor => donor.IsActive);
        }

        foreach (var word in DonorSearch.Words(q))
        {
            var pattern = $"%{EscapeLike(word)}%";
            query = query.Where(donor => EF.Functions.Like(donor.SearchName, pattern, LikeEscape));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = (totalCount + pageSize - 1) / pageSize;
        var skip = (long)(page - 1) * pageSize;
        var items = skip >= totalCount
            ? []
            : await Sorted(query, sort).Skip((int)skip).Take(pageSize).Select(AsSummary).ToListAsync(cancellationToken);

        return new PagedResult<DonorSummaryDto>(items, page, pageSize, totalCount, totalPages);
    }

    /// <summary>
    /// Returns one donor, or 404 if no donor has this id.
    /// </summary>
    /// <param name="id">Identifier of the donor.</param>
    /// <param name="cancellationToken">Stops the query when the request is cancelled.</param>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DonorDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var donor = await db.Donors.SingleOrDefaultAsync(donor => donor.Id == id, cancellationToken);
        return donor is null ? NotFound() : ToDto(donor);
    }

    /// <summary>
    /// Adds a donor. Its Business Central code, if any, must be new.
    /// </summary>
    /// <param name="request">Fields of the new donor.</param>
    /// <param name="cancellationToken">Stops the save when the request is cancelled.</param>
    [HttpPost]
    [Authorize(Policy = Permissions.ManageDonors)]
    public async Task<ActionResult<DonorDto>> Create(DonorRequest request, CancellationToken cancellationToken)
    {
        if (!DonorValidator.TryNormalize(request, out var fields, out var errors))
        {
            return ValidationProblem(new ValidationProblemDetails(errors));
        }

        var donor = new Donor();
        Apply(donor, fields);
        db.Donors.Add(donor);

        if (await TrySaveAsync(cancellationToken) is { } conflict)
        {
            return conflict;
        }

        return CreatedAtAction(nameof(Get), new { id = donor.Id }, ToDto(donor));
    }

    /// <summary>
    /// Replaces the fields of a donor, or returns 404 if no donor has this id, even when it is deleted during the edit.
    /// The Business Central code must stay unique. The date of the last change only moves when a field changes.
    /// </summary>
    /// <param name="id">Identifier of the donor.</param>
    /// <param name="request">New fields of the donor.</param>
    /// <param name="cancellationToken">Stops the save when the request is cancelled.</param>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.ManageDonors)]
    public async Task<ActionResult<DonorDto>> Update(Guid id, DonorRequest request, CancellationToken cancellationToken)
    {
        if (!DonorValidator.TryNormalize(request, out var fields, out var errors))
        {
            return ValidationProblem(new ValidationProblemDetails(errors));
        }

        var donor = await db.Donors.SingleOrDefaultAsync(donor => donor.Id == id, cancellationToken);
        if (donor is null)
        {
            return NotFound();
        }

        if (request.Version is null)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(request.Version)] = ["Version is required: send the one received with the donor."],
            }));
        }

        if (donor.Version != request.Version)
        {
            return EditedMeanwhile();
        }

        Apply(donor, fields);
        if (db.Entry(donor).State == EntityState.Modified)
        {
            donor.UpdatedAt = DateTimeOffset.UtcNow;
        }

        if (await TrySaveAsync(cancellationToken) is { } conflict)
        {
            return conflict;
        }

        return ToDto(donor);
    }

    /// <summary>
    /// Returns the activity of a donor: donations, receipts issued and their value. Its receipts are listed by
    /// <c>GET api/receipts?donorId=</c>.
    /// </summary>
    /// <param name="id">Identifier of the donor.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpGet("{id:guid}/activity")]
    public async Task<ActionResult<DonorActivityDto>> Activity(Guid id, CancellationToken cancellationToken) =>
        await receipts.GetDonorActivityAsync(id, cancellationToken) is { } activity ? activity : NotFound();

    /// <summary>
    /// Value of <c>code</c> in the 409 answer when the donor changed since it was opened.
    /// </summary>
    public const string EditedMeanwhileCode = "edited-meanwhile";

    /// <summary>
    /// Builds the 409 answer when the donor changed since it was opened. Nothing is saved.
    /// </summary>
    private ConflictObjectResult EditedMeanwhile()
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Donor changed in the meantime",
            Detail = "Another employee changed this donor since you opened it. Reload it, then apply your changes again.",
        };
        problem.Extensions["code"] = EditedMeanwhileCode;
        return Conflict(problem);
    }

    /// <summary>
    /// Character that makes the next character of a LIKE pattern literal.
    /// </summary>
    private const string LikeEscape = "\\";

    /// <summary>
    /// Makes %, _ and the escape character literal in a search word, so they match themselves instead of any text.
    /// </summary>
    /// <param name="word">Word of the search.</param>
    /// <returns>The word, safe to put inside a LIKE pattern.</returns>
    private static string EscapeLike(string word) => word
        .Replace(LikeEscape, LikeEscape + LikeEscape)
        .Replace("%", LikeEscape + "%")
        .Replace("_", LikeEscape + "_");

    /// <summary>
    /// Sorts the donors. The id breaks ties, so the order never changes between two pages and no donor is repeated or skipped.
    /// </summary>
    /// <param name="query">Donors to sort.</param>
    /// <param name="sort">One of <see cref="Sorts"/>.</param>
    /// <returns>The sorted donors.</returns>
    private static IQueryable<Donor> Sorted(IQueryable<Donor> query, string sort) => sort switch
    {
        "-name" => query.OrderByDescending(donor => donor.Name).ThenBy(donor => donor.Id),
        "createdAt" => query.OrderBy(donor => donor.CreatedAt).ThenBy(donor => donor.Id),
        "-createdAt" => query.OrderByDescending(donor => donor.CreatedAt).ThenBy(donor => donor.Id),
        _ => query.OrderBy(donor => donor.Name).ThenBy(donor => donor.Id),
    };

    private static void Apply(Donor donor, DonorFields fields)
    {
        donor.Name = fields.Name;
        donor.Type = fields.Type;
        donor.Address = fields.Address;
        donor.City = fields.City;
        donor.Province = fields.Province;
        donor.PostalCode = fields.PostalCode;
        donor.ContactPerson = fields.ContactPerson;
        donor.Email = fields.Email;
        donor.Phone = fields.Phone;
        donor.Notes = fields.Notes;
        donor.BusinessCentralCode = fields.BusinessCentralCode;
    }

    /// <summary>
    /// Saves the changes, and turns the expected save errors into answers.
    /// </summary>
    /// <param name="cancellationToken">Stops the save when the request is cancelled.</param>
    /// <returns>Null when saved, 404 when the donor was deleted after it was read, or 409 when the Business Central code is already used.</returns>
    private async Task<ActionResult?> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // Another employee deleted or saved this donor between the check of the version and this save.
            return await exception.Entries[0].GetDatabaseValuesAsync(cancellationToken) is null ? NotFound() : EditedMeanwhile();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres
            && postgres.ConstraintName == DonorConfiguration.BusinessCentralCodeIndex)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Business Central code already used",
                Detail = "A donor with this Business Central code already exists.",
            });
        }
    }
}
