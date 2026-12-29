using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// Shows the donation lines brought in by imports, with the numbers used to value them and their totals,
/// so the calculation can be checked by hand. The values are the ones frozen at import time.
/// </summary>
[ApiController]
[Route("api/donation-lines")]
[Authorize(Policy = Permissions.ManageDonations)]
public class DonationLinesController(MoissonDbContext db) : ControllerBase
{
    /// <summary>
    /// Most rows a request can ask for in one page.
    /// </summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// Lists the valued lines, newest donation first, optionally for one donor or one import.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<DonationLineDto>>> List(
        [FromQuery] Guid? donorId,
        [FromQuery] Guid? importId,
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

        var lines = Lines(donorId, importId);
        var totalCount = await lines.CountAsync(cancellationToken);
        var items = await lines
            .OrderByDescending(f => f.DonationDate)
            .ThenBy(f => f.Donor.Name)
            .ThenBy(f => f.SourceKey)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(f => new DonationLineDto(
                f.Id,
                f.DonationImportId!.Value,
                f.DonationImport!.DocumentNumber,
                f.DonationDate,
                f.DonorId,
                f.Donor.Name,
                f.BusinessCentralCode,
                f.Name,
                f.CatalogItem == null ? null : f.CatalogItem.Name,
                f.Quantity,
                f.Unit,
                f.UnitPrice!.Value,
                f.PriceEffectiveDate!.Value,
                f.Quality,
                f.QualityPercent!.Value,
                f.Value!.Value))
            .ToListAsync(cancellationToken);

        return new PagedResult<DonationLineDto>(items, page, pageSize, totalCount, (totalCount + pageSize - 1) / pageSize);
    }

    /// <summary>
    /// Adds up the valued lines per donor and in all, with the same filters as the list.
    /// </summary>
    [HttpGet("totals")]
    public async Task<ActionResult<DonationTotalsDto>> Totals(
        [FromQuery] Guid? donorId,
        [FromQuery] Guid? importId,
        CancellationToken cancellationToken)
    {
        var donors = await Lines(donorId, importId)
            .GroupBy(f => new { f.DonorId, f.Donor.Name })
            .Select(g => new DonorTotalDto(g.Key.DonorId, g.Key.Name, g.Count(), g.Sum(f => f.Value!.Value)))
            .ToListAsync(cancellationToken);
        donors = [.. donors.OrderBy(d => d.DonorName, StringComparer.CurrentCulture).ThenBy(d => d.DonorId)];

        return new DonationTotalsDto(donors, donors.Sum(d => d.LineCount), donors.Sum(d => d.Total));
    }

    private IQueryable<FoodItem> Lines(Guid? donorId, Guid? importId)
    {
        var lines = db.FoodItems.Where(f => f.DonationImportId != null && f.Value != null);
        if (donorId is { } donor)
        {
            lines = lines.Where(f => f.DonorId == donor);
        }

        if (importId is { } import)
        {
            lines = lines.Where(f => f.DonationImportId == import);
        }

        return lines;
    }
}
