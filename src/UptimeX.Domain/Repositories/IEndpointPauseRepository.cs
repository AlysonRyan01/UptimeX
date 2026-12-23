using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public interface IEndpointPauseRepository
{
    void Add(EndpointPause pause);

    /// <summary>Pausa aberta (rastreada) do endpoint, ou nula.</summary>
    Task<EndpointPause?> GetOpenAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default);
}
