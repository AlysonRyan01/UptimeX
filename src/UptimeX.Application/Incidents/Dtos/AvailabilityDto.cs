namespace UptimeX.Application.Incidents.Dtos;

/// <summary>Disponibilidade calculada sob demanda; `AvailabilityPercent` nulo significa "sem dados".</summary>
public sealed record AvailabilityDto(
    DateTimeOffset From,
    DateTimeOffset To,
    double? AvailabilityPercent,
    int IncidentCount,
    long DowntimeSeconds,
    long MonitoredSeconds,
    int? EndpointsConsidered);
