using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Catalog;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// Helps match Business Central items to catalog items: lists the items that imports could not value,
/// and proposes catalog items for one of them. Nothing here saves a mapping: a person confirms it with
/// <see cref="BcItemMappingsController"/>.
/// </summary>
[ApiController]
[Route("api/bc-item-reconciliation")]
[Authorize(Policy = Permissions.ManageDonations)]
public class BcItemReconciliationController(MoissonDbContext db) : ControllerBase
{
    /// <summary>
    /// Most rows a request can ask for in one page.
    /// </summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Lists the Business Central codes rejected by an import because they had no mapping, and that still have none.
    /// The codes rejected most often come first. TotalCount is the counter of items to match.
    /// </summary>
    [HttpGet("unmatched")]
    public async Task<ActionResult<PagedResult<UnmatchedBcItemDto>>> Unmatched(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > MaxPageSize)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid page",
                Detail = $"page must be 1 or more, and pageSize between 1 and {MaxPageSize}.",
            });
        }

        var rows = await db.DonationImportErrors
            .Where(e => e.Code == DonationImportErrorCode.UnmappedItem
                && e.BusinessCentralCode != null
                && !db.BcItemMappings.Any(m => m.BusinessCentralCode == e.BusinessCentralCode))
            .Select(e => new { Code = e.BusinessCentralCode!, e.Description, e.Unit, e.DonationImport.ImportedAt })
            .ToListAsync(cancellationToken);

        var items = rows
            .GroupBy(row => row.Code, StringComparer.Ordinal)
            .Select(rowsOfCode =>
            {
                var latest = rowsOfCode.MaxBy(row => row.ImportedAt)!;
                return new UnmatchedBcItemDto(rowsOfCode.Key, latest.Description, latest.Unit, rowsOfCode.Count(), latest.ImportedAt);
            })
            .OrderByDescending(item => item.Rows)
            .ThenBy(item => item.BusinessCentralCode, StringComparer.Ordinal)
            .ToList();

        return new PagedResult<UnmatchedBcItemDto>(
            [.. items.Skip((page - 1) * pageSize).Take(pageSize)],
            page,
            pageSize,
            items.Count,
            (items.Count + pageSize - 1) / pageSize);
    }

    /// <summary>
    /// Proposes at most 5 active catalog items for a Business Central item, the surest first, each with its unit and category.
    /// The proposals are not saved.
    /// </summary>
    /// <param name="code">Business Central item code.</param>
    /// <param name="description">Business Central description, used to compare names.</param>
    /// <param name="unit">Unit of the Business Central line, used to flag a catalog item priced in another unit.</param>
    /// <param name="cancellationToken">Token that cancels the database query.</param>
    [HttpGet("suggestions")]
    public async Task<ActionResult<IReadOnlyList<BcItemSuggestionDto>>> Suggestions(
        [FromQuery] string? code,
        [FromQuery] string? description,
        [FromQuery] string? unit,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["code"] = ["The Business Central code of the item is required."],
            }));
        }

        var catalogItems = await db.CatalogItems.AsNoTracking().Where(c => c.IsActive).ToListAsync(cancellationToken);
        return Ok(BcItemSuggestions.Suggest(code, description, unit, catalogItems));
    }
}
