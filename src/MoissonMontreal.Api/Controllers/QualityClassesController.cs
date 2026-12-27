using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// Lists the quality classes and changes their percentages. Class A stays at 100 % and class C at 0 %, as the PRD says.
/// Receipts keep the percentage they were made with, so a change only applies to the donations valued after it.
/// </summary>
/// <param name="db">Database context of the request.</param>
[ApiController]
[Route("api/quality-classes")]
public class QualityClassesController(MoissonDbContext db) : ControllerBase
{
    /// <summary>
    /// Classes whose percentages never change.
    /// </summary>
    private static readonly string[] FixedClasses = ["A", "C"];

    /// <summary>
    /// Lists the classes by code.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpGet]
    public async Task<IReadOnlyList<QualityClassDto>> List(CancellationToken cancellationToken) =>
        [.. (await db.QualityClasses.AsNoTracking().OrderBy(q => q.Code).ToListAsync(cancellationToken)).Select(ToDto)];

    /// <summary>
    /// Changes the default percentage and the range of a class.
    /// </summary>
    /// <param name="code">Code of the class.</param>
    /// <param name="request">New percentages.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpPut("{code}")]
    [Authorize(Policy = Permissions.ManageQualityPercentages)]
    public async Task<ActionResult<QualityClassDto>> Update(string code, QualityClassRequest request, CancellationToken cancellationToken)
    {
        var quality = await db.QualityClasses.SingleOrDefaultAsync(q => q.Code == code, cancellationToken);
        if (quality is null)
        {
            return NotFound();
        }

        if (FixedClasses.Contains(quality.Code))
        {
            return Conflict(ProblemDetailsFactory.CreateProblemDetails(
                HttpContext, StatusCodes.Status409Conflict, title: "Fixed percentage", detail: $"The percentage of class {quality.Code} never changes."));
        }

        var errors = new Dictionary<string, string[]>();
        Check(request.MinPercentage, nameof(request.MinPercentage), errors);
        Check(request.MaxPercentage, nameof(request.MaxPercentage), errors);
        Check(request.Percentage, nameof(request.Percentage), errors);
        if (errors.Count == 0 && request.MinPercentage > request.MaxPercentage)
        {
            errors[nameof(request.MaxPercentage)] = ["The highest percentage cannot be below the lowest."];
        }
        else if (errors.Count == 0 && (request.Percentage < request.MinPercentage || request.Percentage > request.MaxPercentage))
        {
            errors[nameof(request.Percentage)] = ["The default percentage must be between the lowest and the highest."];
        }

        if (errors.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(errors));
        }

        quality.MinPercentage = request.MinPercentage!.Value;
        quality.MaxPercentage = request.MaxPercentage!.Value;
        quality.Percentage = request.Percentage!.Value;
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(quality);
    }

    /// <summary>
    /// Refuses a missing percentage, one outside 0 to 100, or one with more than 2 decimals.
    /// </summary>
    private static void Check(decimal? percentage, string field, Dictionary<string, string[]> errors)
    {
        if (percentage is not (>= 0 and <= 100) || decimal.Round(percentage.Value, 2) != percentage.Value)
        {
            errors[field] = ["The percentage must be between 0 and 100, with at most 2 decimals."];
        }
    }

    /// <summary>
    /// Turns a class into the shape returned by the API.
    /// </summary>
    private static QualityClassDto ToDto(QualityClass q) =>
        new(q.Code, q.Name, q.Percentage, q.MinPercentage, q.MaxPercentage, FixedClasses.Contains(q.Code));
}
