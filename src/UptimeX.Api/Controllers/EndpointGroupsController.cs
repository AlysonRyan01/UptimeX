using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UptimeX.Api.Contracts.Groups;
using UptimeX.Api.Extensions;
using UptimeX.Application.EndpointGroups.Commands.CreateGroup;
using UptimeX.Application.EndpointGroups.Commands.DeleteGroup;
using UptimeX.Application.EndpointGroups.Commands.UpdateGroup;
using UptimeX.Application.EndpointGroups.Dtos;
using UptimeX.Application.EndpointGroups.Queries.ListGroups;
using UptimeX.Shared;

namespace UptimeX.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/groups")]
public sealed class EndpointGroupsController(
    CreateGroupHandler createGroupHandler,
    ListGroupsHandler listGroupsHandler,
    UpdateGroupHandler updateGroupHandler,
    DeleteGroupHandler deleteGroupHandler) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<GroupDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var result = await listGroupsHandler.HandleAsync(
            new ListGroupsQuery(page, pageSize),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPost]
    [ProducesResponseType(typeof(GroupDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateGroupRequest request,
        CancellationToken cancellationToken)
    {
        var result = await createGroupHandler.HandleAsync(
            new CreateGroupCommand(request.Name, request.Description),
            cancellationToken);

        if (result.IsFailure)
        {
            return this.ToProblemResult(result.Error);
        }

        return Created($"/api/v1/groups/{result.Value.Id}", result.Value);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(GroupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateGroupRequest request,
        CancellationToken cancellationToken)
    {
        var result = await updateGroupHandler.HandleAsync(
            new UpdateGroupCommand(id, request.Name, request.Description),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await deleteGroupHandler.HandleAsync(
            new DeleteGroupCommand(id),
            cancellationToken);

        return result.ToNoContent(this);
    }
}
