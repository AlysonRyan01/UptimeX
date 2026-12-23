using Microsoft.EntityFrameworkCore;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;
using UptimeX.Shared;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class EndpointRepository(AppDbContext dbContext) : IEndpointRepository
{
    public Task<Endpoint?> GetByIdAsync(
        Guid tenantId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        dbContext.Endpoints
            .Include(endpoint => endpoint.Group)
            .FirstOrDefaultAsync(
                endpoint => endpoint.Id == id
                    && endpoint.TenantId == tenantId
                    && !endpoint.IsDeleted,
                cancellationToken);

    public async Task<PagedResult<Endpoint>> ListAsync(
        Guid tenantId,
        string? search,
        Guid? groupId,
        bool ungrouped,
        bool? isActive,
        int page,
        int pageSize,
        EndpointHealthState? state = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Endpoints
            .AsNoTracking()
            .Include(endpoint => endpoint.Group)
            .Where(endpoint => endpoint.TenantId == tenantId && !endpoint.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLike(search.Trim())}%";
            query = query.Where(endpoint =>
                EF.Functions.ILike(endpoint.Name, pattern)
                || EF.Functions.ILike(endpoint.Url, pattern));
        }

        if (groupId.HasValue)
        {
            query = query.Where(endpoint => endpoint.GroupId == groupId.Value);
        }
        else if (ungrouped)
        {
            query = query.Where(endpoint => endpoint.GroupId == null);
        }

        if (isActive.HasValue)
        {
            query = query.Where(endpoint => endpoint.IsActive == isActive.Value);
        }

        if (state.HasValue)
        {
            query = ApplyState(query, state.Value);
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(endpoint => endpoint.Name)
            .ThenBy(endpoint => endpoint.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return new PagedResult<Endpoint>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<EndpointStateCounts> CountByStateAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        var endpoints = dbContext.Endpoints
            .AsNoTracking()
            .Where(endpoint => endpoint.TenantId == tenantId && !endpoint.IsDeleted);

        var total = await endpoints.CountAsync(cancellationToken);
        var paused = await ApplyState(endpoints, EndpointHealthState.Paused).CountAsync(cancellationToken);
        var online = await ApplyState(endpoints, EndpointHealthState.Online).CountAsync(cancellationToken);
        var offline = await ApplyState(endpoints, EndpointHealthState.Offline).CountAsync(cancellationToken);

        // Aguardando é o restante, para a soma sempre fechar com o total.
        return new EndpointStateCounts(online, offline, Math.Max(0, total - paused - online - offline), paused);
    }

    public void Add(Endpoint endpoint) => dbContext.Endpoints.Add(endpoint);

    public async Task<IReadOnlyList<Endpoint>> GetByGroupAsync(
        Guid tenantId,
        Guid groupId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Endpoints
            .Where(endpoint => endpoint.TenantId == tenantId
                && endpoint.GroupId == groupId
                && !endpoint.IsDeleted)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountByGroupIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> groupIds,
        CancellationToken cancellationToken = default)
    {
        var ids = groupIds.ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        return await dbContext.Endpoints
            .Where(endpoint => endpoint.TenantId == tenantId
                && !endpoint.IsDeleted
                && endpoint.GroupId != null
                && ids.Contains(endpoint.GroupId.Value))
            .GroupBy(endpoint => endpoint.GroupId!.Value)
            .Select(group => new { GroupId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.GroupId, item => item.Count, cancellationToken);
    }

    private IQueryable<Endpoint> ApplyState(IQueryable<Endpoint> query, EndpointHealthState state)
    {
        var health = dbContext.EndpointHealth;
        return state switch
        {
            EndpointHealthState.Paused => query.Where(endpoint => !endpoint.IsActive),
            EndpointHealthState.Waiting => query.Where(endpoint => endpoint.IsActive
                && !health.Any(item => item.EndpointId == endpoint.Id
                    && item.State != EndpointHealthState.Waiting)),
            _ => query.Where(endpoint => endpoint.IsActive
                && health.Any(item => item.EndpointId == endpoint.Id && item.State == state))
        };
    }

    private static string EscapeLike(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
