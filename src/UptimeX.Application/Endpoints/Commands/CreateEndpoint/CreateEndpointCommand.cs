namespace UptimeX.Application.Endpoints.Commands.CreateEndpoint;

public sealed record CreateEndpointCommand(
    string? Name,
    string? Url,
    string? Method,
    int? IntervalSeconds,
    int? TimeoutSeconds,
    IReadOnlyList<int>? ExpectedStatusCodes,
    bool? IsActive,
    Guid? GroupId);
