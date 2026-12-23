using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UptimeX.Api.Extensions;
using UptimeX.Api.Contracts.Incidents;
using UptimeX.Application.Incidents.Commands.ResolveIncident;
using UptimeX.Application.Incidents.Commands.UpdateIncidentDescription;
using UptimeX.Application.Incidents.Dtos;
using UptimeX.Application.Incidents.Queries.GetAvailability;
using UptimeX.Application.Incidents.Queries.GetIncident;
using UptimeX.Application.Incidents.Queries.ListIncidents;
using UptimeX.Application.Notifications.Dtos;
using UptimeX.Application.Notifications.Queries.ListIncidentNotifications;

namespace UptimeX.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/incidents")]
public sealed class IncidentsController(
    ListIncidentsHandler listIncidentsHandler,
    GetIncidentHandler getIncidentHandler,
    ResolveIncidentHandler resolveIncidentHandler,
    UpdateIncidentDescriptionHandler updateIncidentDescriptionHandler,
    GetOrganizationAvailabilityHandler organizationAvailabilityHandler,
    ListIncidentNotificationsHandler listIncidentNotificationsHandler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IncidentPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? endpointId,
        [FromQuery] string? status,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var result = await listIncidentsHandler.HandleAsync(
            new ListIncidentsQuery(endpointId, status, from, to, page, pageSize),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("availability")]
    [ProducesResponseType(typeof(AvailabilityDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> OrganizationAvailability(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var result = await organizationAvailabilityHandler.HandleAsync(
            new GetAvailabilityQuery(null, from, to),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(IncidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await getIncidentHandler.HandleAsync(id, cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/resolution")]
    [ProducesResponseType(typeof(IncidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Resolve(
        Guid id,
        [FromBody] IncidentDescriptionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await resolveIncidentHandler.HandleAsync(
            new ResolveIncidentCommand(id, request.Description),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/description")]
    [ProducesResponseType(typeof(IncidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateDescription(
        Guid id,
        [FromBody] IncidentDescriptionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await updateIncidentDescriptionHandler.HandleAsync(
            new UpdateIncidentDescriptionCommand(id, request.Description),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/notifications")]
    [ProducesResponseType(typeof(NotificationListDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListNotifications(Guid id, CancellationToken cancellationToken)
    {
        var result = await listIncidentNotificationsHandler.HandleAsync(id, cancellationToken);

        return result.ToActionResult(this);
    }
}
