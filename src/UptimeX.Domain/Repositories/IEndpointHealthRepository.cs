using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public sealed record ClaimedCheck(Guid EndpointId, Guid TenantId, Guid LeaseToken);

public interface IEndpointHealthRepository
{
    Task<EndpointHealth?> GetAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, EndpointHealth>> GetByEndpointIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> endpointIds,
        CancellationToken cancellationToken = default);

    void Add(EndpointHealth health);

    Task<IReadOnlyList<ClaimedCheck>> ClaimDueAsync(
        DateTimeOffset now,
        int limit,
        int leaseGraceSeconds,
        CancellationToken cancellationToken = default);

    Task<Guid?> TryClaimManualAsync(
        Guid tenantId,
        Guid endpointId,
        DateTimeOffset now,
        int leaseSeconds,
        CancellationToken cancellationToken = default);

    Task ReleaseLeaseAsync(Guid endpointId, Guid leaseToken, CancellationToken cancellationToken = default);

    Task<bool> IsCheckableAsync(Guid endpointId, CancellationToken cancellationToken = default);
}
