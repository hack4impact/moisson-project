using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Answers shared by the receipt endpoints.
/// </summary>
public static class ReceiptProblems
{
    /// <summary>
    /// 422 answer that lists every value missing on the receipt, so the employee knows what to fix.
    /// </summary>
    public static ProblemDetails DataMissing(ProblemDetailsFactory factory, HttpContext context, ReceiptDataMissingException e)
    {
        var problem = factory.CreateProblemDetails(
            context,
            StatusCodes.Status422UnprocessableEntity,
            title: "Receipt data missing",
            detail: string.Join(" ", e.Problems));
        problem.Extensions["problems"] = e.Problems;
        return problem;
    }
}
