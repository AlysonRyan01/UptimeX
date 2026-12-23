using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public interface IEndpointPauseRepository
{
    void Add(EndpointPause pause);

    Task<EndpointPause?> GetOpenAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default);
}
