using UptimeX.Domain.Enums;

namespace UptimeX.Application.Dashboard.Dtos;

public sealed record EndpointCountsDto(int Total, int Online, int Offline, int Waiting, int Paused);

public sealed record ActiveIncidentDto(
    Guid Id,
    Guid EndpointId,
    string EndpointName,
    DateTimeOffset StartedAtUtc,
    int DurationSeconds,
    string? FailureReason,
    bool MonitoringPaused);

public sealed record RecentCheckDto(
    Guid Id,
    Guid EndpointId,
    string EndpointName,
    DateTimeOffset StartedAtUtc,
    bool IsSuccess,
    int? StatusCode,
    int? ResponseTimeMs,
    string? FailureMessage,
    CheckOrigin Origin);

public sealed record DashboardDto(
    DateTimeOffset GeneratedAtUtc,
    string Period,
    DateTimeOffset From,
    DateTimeOffset To,
    EndpointCountsDto Endpoints,
    double? AvailabilityPercent,
    double? AverageResponseTimeMs,
    int ActiveIncidentCount,
    IReadOnlyList<ActiveIncidentDto> ActiveIncidents,
    IReadOnlyList<RecentCheckDto> RecentChecks);
