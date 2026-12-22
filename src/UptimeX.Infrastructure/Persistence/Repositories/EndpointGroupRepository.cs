using Microsoft.EntityFrameworkCore;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;
using UptimeX.Shared;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class EndpointGroupRepository(AppDbContext dbContext) : IEndpointGroupRepository
{
    public Task<EndpointGroup?> GetByIdAsync(
        Guid tenantId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        dbContext.EndpointGroups.FirstOrDefaultAsync(
            group => group.Id == id && group.TenantId == tenantId,
            cancellationToken);

    public async Task<PagedResult<EndpointGroup>> ListAsync(
        Guid tenantId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.EndpointGroups
            .AsNoTracking()
            .Where(group => group.TenantId == tenantId);

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(group => group.Name)
            .ThenBy(group => group.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<EndpointGroup>(items, page, pageSize, totalItems, totalPages);
    }

    public Task<bool> NameExistsAsync(
        Guid tenantId,
        string normalizedName,
        Guid? excludeId,
        CancellationToken cancellationToken = default) =>
        dbContext.EndpointGroups.AnyAsync(
            group => group.TenantId == tenantId
                && group.NormalizedName == normalizedName
                && (!excludeId.HasValue || group.Id != excludeId.Value),
            cancellationToken);

    public void Add(EndpointGroup group) => dbContext.EndpointGroups.Add(group);

    public void Remove(EndpointGroup group) => dbContext.EndpointGroups.Remove(group);
}
