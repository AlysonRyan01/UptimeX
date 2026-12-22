using UptimeX.Domain.Entities;
using UptimeX.Shared;

namespace UptimeX.Domain.Repositories;

public interface IEndpointGroupRepository
{
    Task<EndpointGroup?> GetByIdAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default);

    Task<PagedResult<EndpointGroup>> ListAsync(
        Guid tenantId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<bool> NameExistsAsync(
        Guid tenantId,
        string normalizedName,
        Guid? excludeId,
        CancellationToken cancellationToken = default);

    void Add(EndpointGroup group);

    void Remove(EndpointGroup group);
}
