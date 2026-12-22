namespace UptimeX.Application.Endpoints.Commands.UpdateEndpoint;

public sealed record UpdateEndpointCommand(
    Guid Id,
    string? Name,
    string? Url,
    string? Method,
    int? IntervalSeconds,
    int? TimeoutSeconds,
    IReadOnlyList<int>? ExpectedStatusCodes,
    Guid? GroupId);
