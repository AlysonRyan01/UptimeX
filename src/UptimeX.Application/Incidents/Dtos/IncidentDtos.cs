using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Incidents.Dtos;

public sealed record ResolvedByDto(Guid Id, string Name);

public sealed record IncidentDto(
    Guid Id,
    Guid EndpointId,
    string EndpointName,
    IncidentStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    int DurationSeconds,
    bool IsOngoing,
    bool MonitoringPaused,
    string? FailureMessage,
    string? Description,
    ResolvedByDto? ResolvedBy)
{
    public static IncidentDto FromView(IncidentView view, DateTimeOffset now)
    {
        var incident = view.Incident;
        var end = incident.EndedAtUtc ?? now;
        var duration = (int)Math.Clamp((end - incident.StartedAtUtc).TotalSeconds, 0, int.MaxValue);
        var resolvedBy = incident.ResolvedByUserId is { } userId && view.ResolvedByName is { } name
            ? new ResolvedByDto(userId, name)
            : null;

        return new IncidentDto(
            incident.Id,
            incident.EndpointId,
            view.EndpointName,
            incident.Status,
            incident.StartedAtUtc,
            incident.EndedAtUtc,
            duration,
            incident.IsOpen,
            incident.IsOpen && !view.EndpointIsActive,
            incident.FailureMessage,
            incident.Description,
            resolvedBy);
    }
}

public sealed record IncidentPageDto(IReadOnlyList<IncidentDto> Items, int Page, int PageSize, int TotalCount);
