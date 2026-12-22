using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;
using UptimeX.Shared;

namespace UptimeX.Application.Endpoints.Queries.ListEndpoints;

public sealed class ListEndpointsHandler(
    ListEndpointsQueryValidator validator,
    IEndpointRepository endpointRepository,
    ICurrentUser currentUser)
{
    public async Task<Result<PagedResult<EndpointDto>>> HandleAsync(
        ListEndpointsQuery query,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(query, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<PagedResult<EndpointDto>>(validationError);
        }

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? 20;
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();

        var result = await endpointRepository.ListAsync(
            currentUser.TenantId,
            search,
            query.GroupId,
            query.Ungrouped ?? false,
            query.IsActive,
            page,
            pageSize,
            cancellationToken);

        var items = result.Items.Select(EndpointDto.FromEntity).ToList();
        return Result.Success(
            new PagedResult<EndpointDto>(
                items,
                result.Page,
                result.PageSize,
                result.TotalItems,
                result.TotalPages));
    }
}
