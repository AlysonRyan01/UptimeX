using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Shared;

namespace UptimeX.Domain.Repositories;

public interface IEndpointRepository
{
    Task<Endpoint?> GetByIdAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default);

    Task<PagedResult<Endpoint>> ListAsync(
        Guid tenantId,
        string? search,
        Guid? groupId,
        bool ungrouped,
        bool? isActive,
        int page,
        int pageSize,
        EndpointHealthState? state = null,
        CancellationToken cancellationToken = default);

    void Add(Endpoint endpoint);

    Task<IReadOnlyList<Endpoint>> GetByGroupAsync(
        Guid tenantId,
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, int>> CountByGroupIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> groupIds,
        CancellationToken cancellationToken = default);
}
