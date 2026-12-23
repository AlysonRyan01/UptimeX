using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UptimeX.Api.Extensions;
using UptimeX.Application.Dashboard.Dtos;
using UptimeX.Application.Dashboard.Queries.GetDashboard;

namespace UptimeX.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/dashboard")]
public sealed class DashboardController(GetDashboardHandler getDashboardHandler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(DashboardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get([FromQuery] string? period, CancellationToken cancellationToken)
    {
        var result = await getDashboardHandler.HandleAsync(new GetDashboardQuery(period), cancellationToken);

        return result.ToActionResult(this);
    }
}
