using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using MoissonMontreal.Api.Authorization;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using Npgsql;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

using MoissonMontreal.Api.Pricing;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Pricing;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// Reads the price history of a catalog item and the price in effect on a given day.
/// </summary>
/// <param name="prices">Service that reads the price grid.</param>
/// <param name="db">Database context of the request.</param>
/// <param name="users">Service that finds the app account of the signed-in employee.</param>
[ApiController]
[Route("api/catalog-items/{catalogItemId:guid}/prices")]
public class CatalogItemPricesController(PriceService prices, MoissonDbContext db, UserLookupService users) : ControllerBase
{
    /// <summary>
    /// Returns every price the catalog item has had, oldest effective date first.
    /// </summary>
    /// <param name="catalogItemId">Identifier of the catalog item.</param>
    /// <param name="cancellationToken">Token cancelled when the client aborts the request.</param>
    /// <returns>200 with the price history (an empty list when the item has no price yet), or 404 when the item does not exist.</returns>
    [HttpGet]
    [ProducesResponseType<PriceHistoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PriceHistoryDto>> GetHistory(Guid catalogItemId, CancellationToken cancellationToken)
    {
        try
        {
            var item = await prices.GetPriceHistoryAsync(catalogItemId, cancellationToken);
            return new PriceHistoryDto(item.Id, item.Name, item.Prices.Select(ToDto).ToList());
        }
        catch (CatalogItemNotFoundException e)
        {
            return CatalogItemNotFound(e);
        }
    }

    /// <summary>
    /// Returns the price of the catalog item in effect on a day: the one with the latest effective date on or before that day.
    /// </summary>
    /// <param name="catalogItemId">Identifier of the catalog item.</param>
    /// <param name="date">Day to find the price for, in the format yyyy-MM-dd.</param>
    /// <param name="cancellationToken">Token cancelled when the client aborts the request.</param>
    /// <returns>
    /// 200 with the price, 404 when the item does not exist or has no price on that day, or 400 when the date is missing or invalid.
    /// </returns>
    [HttpGet("in-effect")]
    [ProducesResponseType<PriceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PriceDto>> GetPriceInEffect(
        Guid catalogItemId,
        [FromQuery, BindRequired] DateOnly date,
        CancellationToken cancellationToken)
    {
        try
        {
            return ToDto(await prices.GetPriceInEffectAsync(catalogItemId, date, cancellationToken));
        }
        catch (CatalogItemNotFoundException e)
        {
            return CatalogItemNotFound(e);
        }
        catch (PriceNotFoundException e)
        {
            var problem = ProblemDetailsFactory.CreateProblemDetails(
                HttpContext, StatusCodes.Status404NotFound, title: "No price on this date", detail: e.Message);
            problem.Extensions["catalogItemId"] = e.CatalogItemId;
            problem.Extensions["date"] = e.Date;
            problem.Extensions["firstEffectiveDate"] = e.FirstEffectiveDate;
            return NotFound(problem);
        }
    }

    /// <summary>
    /// Adds a price to an item. The earlier prices are kept, and donations already valued do not change.
    /// </summary>
    /// <param name="catalogItemId">Identifier of the item.</param>
    /// <param name="request">The price.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpPost]
    [Authorize(Policy = Permissions.ManagePriceGrid)]
    public async Task<ActionResult<PriceDto>> Add(Guid catalogItemId, PriceRequest request, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.UnitPrice is not (> 0 and <= MaxUnitPrice) || decimal.Round(request.UnitPrice.Value, 4) != request.UnitPrice.Value)
        {
            errors[nameof(request.UnitPrice)] = ["UnitPrice must be greater than 0, with at most 4 decimals."];
        }

        if (request.EffectiveDate is null)
        {
            errors[nameof(request.EffectiveDate)] = ["EffectiveDate is required."];
        }

        var source = request.Source?.Trim();
        if (source?.Length > Price.SourceMaxLength)
        {
            errors[nameof(request.Source)] = [$"Source must be {Price.SourceMaxLength} characters or fewer."];
        }

        if (errors.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(errors));
        }

        if (!await db.CatalogItems.AnyAsync(c => c.Id == catalogItemId, cancellationToken))
        {
            return CatalogItemNotFound(new CatalogItemNotFoundException(catalogItemId));
        }

        if (await users.FindActiveUserAsync(User, cancellationToken) is not { } user)
        {
            return Forbid();
        }

        var price = new Price
        {
            CatalogItemId = catalogItemId,
            UnitPrice = request.UnitPrice!.Value,
            EffectiveDate = request.EffectiveDate!.Value,
            Source = string.IsNullOrEmpty(source) ? null : source,
            CreatedBy = user,
        };
        db.Prices.Add(price);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(ProblemDetailsFactory.CreateProblemDetails(
                HttpContext,
                StatusCodes.Status409Conflict,
                title: "Price already set for this date",
                detail: "This item already has a price that starts on this date. Delete it first to correct it."));
        }

        return CreatedAtAction(nameof(GetHistory), new { catalogItemId }, ToDto(price));
    }

    /// <summary>
    /// Deletes a price entered by mistake. Donations and receipts keep their own copy of the price, so they do not change.
    /// </summary>
    /// <param name="catalogItemId">Identifier of the item.</param>
    /// <param name="priceId">Identifier of the price.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpDelete("{priceId:guid}")]
    [Authorize(Policy = Permissions.ManagePriceGrid)]
    public async Task<IActionResult> Delete(Guid catalogItemId, Guid priceId, CancellationToken cancellationToken) =>
        await db.Prices.Where(p => p.Id == priceId && p.CatalogItemId == catalogItemId).ExecuteDeleteAsync(cancellationToken) == 1
            ? NoContent()
            : NotFound();

    /// <summary>
    /// Largest price the prices table can hold.
    /// </summary>
    private const decimal MaxUnitPrice = 99_999_999.9999m;

    private static PriceDto ToDto(Price price) => new(price.Id, price.UnitPrice, price.EffectiveDate, price.CreatedAt, price.Source, price.CreatedBy?.DisplayName);

    private NotFoundObjectResult CatalogItemNotFound(CatalogItemNotFoundException e) =>
        NotFound(ProblemDetailsFactory.CreateProblemDetails(
            HttpContext, StatusCodes.Status404NotFound, title: "Catalog item not found", detail: e.Message));
}