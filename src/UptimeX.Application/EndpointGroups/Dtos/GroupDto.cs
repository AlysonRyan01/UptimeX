namespace UptimeX.Application.EndpointGroups.Dtos;

public sealed record GroupDto(
    Guid Id,
    string Name,
    string? Description,
    int EndpointCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
