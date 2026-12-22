using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UptimeX.Api.Contracts.Endpoints;
using UptimeX.Api.Extensions;
using UptimeX.Application.Endpoints.Commands.CreateEndpoint;
using UptimeX.Application.Endpoints.Commands.DeleteEndpoint;
using UptimeX.Application.Endpoints.Commands.SetEndpointStatus;
using UptimeX.Application.Endpoints.Commands.UpdateEndpoint;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Application.Endpoints.Queries.GetEndpointById;
using UptimeX.Application.Endpoints.Queries.ListEndpoints;
using UptimeX.Shared;

namespace UptimeX.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/endpoints")]
public sealed class EndpointsController(
    CreateEndpointHandler createEndpointHandler,
    ListEndpointsHandler listEndpointsHandler,
    GetEndpointByIdHandler getEndpointByIdHandler,
    UpdateEndpointHandler updateEndpointHandler,
    SetEndpointStatusHandler setEndpointStatusHandler,
    DeleteEndpointHandler deleteEndpointHandler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<EndpointDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? search,
        [FromQuery] Guid? groupId,
        [FromQuery] bool? ungrouped,
        [FromQuery] bool? isActive,
        CancellationToken cancellationToken)
    {
        var result = await listEndpointsHandler.HandleAsync(
            new ListEndpointsQuery(page, pageSize, search, groupId, ungrouped, isActive),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPost]
    [ProducesResponseType(typeof(EndpointDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(
        [FromBody] CreateEndpointRequest request,
        CancellationToken cancellationToken)
    {
        var result = await createEndpointHandler.HandleAsync(
            new CreateEndpointCommand(
                request.Name,
                request.Url,
                request.Method,
                request.IntervalSeconds,
                request.TimeoutSeconds,
                request.ExpectedStatusCodes,
                request.IsActive,
                request.GroupId),
            cancellationToken);

        if (result.IsFailure)
        {
            return this.ToProblemResult(result.Error);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(EndpointDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await getEndpointByIdHandler.HandleAsync(
            new GetEndpointByIdQuery(id),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(EndpointDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateEndpointRequest request,
        CancellationToken cancellationToken)
    {
        var result = await updateEndpointHandler.HandleAsync(
            new UpdateEndpointCommand(
                id,
                request.Name,
                request.Url,
                request.Method,
                request.IntervalSeconds,
                request.TimeoutSeconds,
                request.ExpectedStatusCodes,
                request.GroupId),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(EndpointDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetStatus(
        Guid id,
        [FromBody] EndpointStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await setEndpointStatusHandler.HandleAsync(
            new SetEndpointStatusCommand(id, request.IsActive),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await deleteEndpointHandler.HandleAsync(
            new DeleteEndpointCommand(id),
            cancellationToken);

        return result.ToNoContent(this);
    }
}
