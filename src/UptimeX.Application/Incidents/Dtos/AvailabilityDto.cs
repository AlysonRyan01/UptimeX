namespace UptimeX.Application.Incidents.Dtos;

public sealed record AvailabilityDto(
    DateTimeOffset From,
    DateTimeOffset To,
    double? AvailabilityPercent,
    int IncidentCount,
    long DowntimeSeconds,
    long MonitoredSeconds,
    int? EndpointsConsidered);
