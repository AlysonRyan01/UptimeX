namespace UptimeX.Api.Contracts.Endpoints;

public sealed record UpdateEndpointRequest(
    string? Name,
    string? Url,
    string? Method,
    int? IntervalSeconds,
    int? TimeoutSeconds,
    IReadOnlyList<int>? ExpectedStatusCodes,
    Guid? GroupId);
