using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

/// <summary>`IsOpen` nulo = todos; verdadeiro = abertos; falso = encerrados. `From`/`To` selecionam incidentes que têm interseção com o período.</summary>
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

    /// <summary>Incidente rastreado do tenant, ou nulo.</summary>
    Task<Incident?> GetByIdAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>Incidente aberto (rastreado) do endpoint, ou nulo.</summary>
    Task<Incident?> GetOpenByEndpointAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default);

    Task<IncidentView?> GetViewAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default);

    Task<IncidentViewPage> ListAsync(
        Guid tenantId,
        IncidentListFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Uma linha por endpoint não excluído com tempo monitorado no período (ou apenas o endpoint informado).</summary>
    Task<IReadOnlyList<EndpointAvailabilityRow>> GetAvailabilityAsync(
        Guid tenantId,
        Guid? endpointId,
        DateTimeOffset from,
        DateTimeOffset to,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}
