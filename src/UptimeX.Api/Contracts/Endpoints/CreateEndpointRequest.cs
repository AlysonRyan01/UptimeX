namespace UptimeX.Api.Contracts.Endpoints;

public sealed record CreateEndpointRequest(
    string? Name,
    string? Url,
    string? Method,
    int? IntervalSeconds,
    int? TimeoutSeconds,
    IReadOnlyList<int>? ExpectedStatusCodes,
    bool? IsActive,
    Guid? GroupId);
