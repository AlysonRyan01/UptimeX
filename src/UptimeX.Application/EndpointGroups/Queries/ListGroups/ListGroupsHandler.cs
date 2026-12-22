using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.EndpointGroups.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;
using UptimeX.Shared;

namespace UptimeX.Application.EndpointGroups.Queries.ListGroups;

public sealed class ListGroupsHandler(
    ListGroupsQueryValidator validator,
    IEndpointGroupRepository groupRepository,
    IEndpointRepository endpointRepository,
    ICurrentUser currentUser)
{
    public async Task<Result<PagedResult<GroupDto>>> HandleAsync(
        ListGroupsQuery query,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(query, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<PagedResult<GroupDto>>(validationError);
        }

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? 20;
        var groups = await groupRepository.ListAsync(
            currentUser.TenantId,
            page,
            pageSize,
            cancellationToken);

        var groupIds = groups.Items.Select(group => group.Id).ToList();
        IReadOnlyDictionary<Guid, int> counts = groupIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await endpointRepository.CountByGroupIdsAsync(
                currentUser.TenantId,
                groupIds,
                cancellationToken);

        var items = groups.Items
            .Select(group => new GroupDto(
                group.Id,
                group.Name,
                group.Description,
                counts.GetValueOrDefault(group.Id),
                group.CreatedAtUtc,
                group.UpdatedAtUtc))
            .ToList();

        return Result.Success(
            new PagedResult<GroupDto>(
                items,
                groups.Page,
                groups.PageSize,
                groups.TotalItems,
                groups.TotalPages));
    }
}
