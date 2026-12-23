using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Shared;

namespace UptimeX.Domain.Repositories;

public sealed record EndpointStateCounts(int Online, int Offline, int Waiting, int Paused)
{
    public int Total => Online + Offline + Waiting + Paused;
}

public interface IEndpointRepository
{
    /// <summary>Endpoints não excluídos da organização, contados por estado.</summary>
    Task<EndpointStateCounts> CountByStateAsync(Guid tenantId, CancellationToken cancellationToken = default);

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
