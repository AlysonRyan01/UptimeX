using UptimeX.Application.Monitoring.Dtos;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Endpoints.Dtos;

public sealed record EndpointDto(
    Guid Id,
    string Name,
    string Url,
    EndpointHttpMethod Method,
    int IntervalSeconds,
    int TimeoutSeconds,
    IReadOnlyList<int> ExpectedStatusCodes,
    bool IsActive,
    EndpointGroupSummaryDto? Group,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    EndpointHealthDto Health)
{
    public static EndpointDto FromEntity(Endpoint endpoint, EndpointHealth? health = null) =>
        FromEntity(
            endpoint,
            endpoint.Group is null
                ? null
                : new EndpointGroupSummaryDto(endpoint.Group.Id, endpoint.Group.Name),
            health);

    public static EndpointDto FromEntity(
        Endpoint endpoint,
        EndpointGroupSummaryDto? group,
        EndpointHealth? health = null) =>
        new(
            endpoint.Id,
            endpoint.Name,
            endpoint.Url,
            endpoint.HttpMethod,
            endpoint.IntervalSeconds,
            endpoint.TimeoutSeconds,
            endpoint.ExpectedStatusCodes,
            endpoint.IsActive,
            group,
            endpoint.CreatedAtUtc,
            endpoint.UpdatedAtUtc,
            EndpointHealthDto.From(endpoint, health));
}
