using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UptimeX.Api.Contracts.Notifications;
using UptimeX.Api.Extensions;
using UptimeX.Application.Notifications.Commands.SetEndpointMuted;
using UptimeX.Application.Notifications.Commands.UpdatePreferences;
using UptimeX.Application.Notifications.Dtos;
using UptimeX.Application.Notifications.Queries.GetPreferences;

namespace UptimeX.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/notifications/preferences")]
public sealed class NotificationsController(
    GetPreferencesHandler getPreferencesHandler,
    UpdatePreferencesHandler updatePreferencesHandler,
    SetEndpointMutedHandler setEndpointMutedHandler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(NotificationPreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await getPreferencesHandler.HandleAsync(cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut]
    [ProducesResponseType(typeof(NotificationPreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update([FromBody] UpdatePreferencesRequest request, CancellationToken cancellationToken)
    {
        var result = await updatePreferencesHandler.HandleAsync(
            new UpdatePreferencesCommand(request.IncidentAlertsEnabled),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("muted-endpoints/{endpointId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Mute(Guid endpointId, CancellationToken cancellationToken)
    {
        var result = await setEndpointMutedHandler.HandleAsync(endpointId, true, cancellationToken);
        return result.ToNoContent(this);
    }

    [HttpDelete("muted-endpoints/{endpointId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unmute(Guid endpointId, CancellationToken cancellationToken)
    {
        var result = await setEndpointMutedHandler.HandleAsync(endpointId, false, cancellationToken);
        return result.ToNoContent(this);
    }
}
