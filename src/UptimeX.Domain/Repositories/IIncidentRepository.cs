using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public sealed record IncidentListFilter(
    Guid? EndpointId,
    bool? IsOpen,
    DateTimeOffset? From,
    DateTimeOffset? To);

public sealed record IncidentView(
    Incident Incident,
    string EndpointName,
    bool EndpointIsActive,
    string? ResolvedByName);

public sealed record IncidentViewPage(IReadOnlyList<IncidentView> Items, int Total);

public sealed record EndpointAvailabilityRow(
    Guid EndpointId,
    long MonitoredSeconds,
    long DowntimeSeconds,
    int IncidentCount);

public interface IIncidentRepository
{
    void Add(Incident incident);

    Task<Incident?> GetByIdAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default);

    Task<Incident?> GetOpenByEndpointAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default);

    Task<IncidentView?> GetViewAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default);

    Task<IncidentViewPage> ListAsync(
        Guid tenantId,
        IncidentListFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EndpointAvailabilityRow>> GetAvailabilityAsync(
        Guid tenantId,
        Guid? endpointId,
        DateTimeOffset from,
        DateTimeOffset to,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}
