using Microsoft.AspNetCore.Mvc;
using MoissonMontreal.Api.Receipts;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Api.Controllers;

/// <summary>
/// Figures of the home page. Any employee with an active account can read them.
/// </summary>
/// <param name="queries">Computes the figures.</param>
[ApiController]
[Route("api/dashboard")]
public class DashboardController(ReceiptQueries queries) : ControllerBase
{
    /// <summary>
    /// Returns the donations of the current month and whether the price grid is out of date.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    [HttpGet]
    public Task<DashboardDto> Get(CancellationToken cancellationToken) => queries.GetDashboardAsync(cancellationToken);
}
