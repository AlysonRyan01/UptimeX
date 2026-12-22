using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Monitoring.Dtos;

public sealed record EndpointHealthDto(
    EndpointHealthState State,
    int ConsecutiveFailures,
    DateTimeOffset? LastCheckAt,
    bool? LastCheckSucceeded,
    int? LastStatusCode,
    int? LastResponseTimeMs,
    string? LastFailureMessage,
    DateTimeOffset? LastStateChangedAt)
{
    public static EndpointHealthDto From(Endpoint endpoint, EndpointHealth? health)
    {
        var state = !endpoint.IsActive
            ? EndpointHealthState.Paused
            : health?.State ?? EndpointHealthState.Waiting;

        return new EndpointHealthDto(
            state,
            health?.ConsecutiveFailures ?? 0,
            health?.LastCheckStartedAtUtc,
            health?.LastCheckSucceeded,
            health?.LastStatusCode,
            health?.LastResponseTimeMs,
            health?.LastFailureMessage,
            health?.LastStateChangedAtUtc);
    }
}

public sealed record CheckResultDto(
    Guid Id,
    CheckOrigin Origin,
    DateTimeOffset StartedAt,
    int DurationMs,
    bool IsSuccess,
    int? StatusCode,
    int? ResponseTimeMs,
    CheckFailureCategory? FailureCategory,
    string? FailureMessage)
{
    public static CheckResultDto From(CheckResult result) =>
        new(
            result.Id,
            result.Origin,
            result.StartedAtUtc,
            result.DurationMs,
            result.IsSuccess,
            result.StatusCode,
            result.ResponseTimeMs,
            result.FailureCategory,
            result.FailureMessage);
}

public sealed record CheckSummaryDto(
    int Total,
    int Successes,
    int Failures,
    double? SuccessRate,
    double? AverageResponseTimeMs);

public sealed record CheckHistoryDto(
    IReadOnlyList<CheckResultDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    CheckSummaryDto Summary);
