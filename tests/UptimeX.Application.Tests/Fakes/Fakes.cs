using UptimeX.Application.Abstractions;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;
using UptimeX.Shared;

namespace UptimeX.Application.Tests.Fakes;

public sealed class FakeCurrentUser(Guid tenantId, Guid? userId = null) : ICurrentUser
{
    public Guid TenantId { get; } = tenantId;

    public Guid UserId { get; } = userId ?? Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    public Guid SessionId { get; } = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
}

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveChangesCalls { get; private set; }

    public Exception? ThrowOnSave { get; set; }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (ThrowOnSave is not null)
        {
            throw ThrowOnSave;
        }

        SaveChangesCalls++;
        return Task.CompletedTask;
    }
}

public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class InMemoryEndpointRepository : IEndpointRepository
{
    public List<Endpoint> AllEndpoints { get; } = [];

    public Task<Endpoint?> GetByIdAsync(
        Guid tenantId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(
            AllEndpoints.FirstOrDefault(endpoint =>
                endpoint.TenantId == tenantId && endpoint.Id == id && !endpoint.IsDeleted));

    public Task<PagedResult<Endpoint>> ListAsync(
        Guid tenantId,
        string? search,
        Guid? groupId,
        bool ungrouped,
        bool? isActive,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Endpoint> query = AllEndpoints.Where(endpoint =>
            endpoint.TenantId == tenantId && !endpoint.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(endpoint =>
                endpoint.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || endpoint.Url.Contains(search, StringComparison.OrdinalIgnoreCase));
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

        var filtered = query
            .OrderBy(endpoint => endpoint.Name, StringComparer.Ordinal)
            .ThenBy(endpoint => endpoint.Id)
            .ToList();

        var totalItems = filtered.Count;
        var items = filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return Task.FromResult(new PagedResult<Endpoint>(items, page, pageSize, totalItems, totalPages));
    }

    public void Add(Endpoint endpoint) => AllEndpoints.Add(endpoint);

    public Task<IReadOnlyList<Endpoint>> GetByGroupAsync(
        Guid tenantId,
        Guid groupId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Endpoint>>(
            AllEndpoints
                .Where(endpoint => endpoint.TenantId == tenantId
                    && endpoint.GroupId == groupId
                    && !endpoint.IsDeleted)
                .ToList());

    public Task<IReadOnlyDictionary<Guid, int>> CountByGroupIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> groupIds,
        CancellationToken cancellationToken = default)
    {
        var counts = groupIds
            .Distinct()
            .ToDictionary(
                id => id,
                id => AllEndpoints.Count(endpoint =>
                    endpoint.TenantId == tenantId && !endpoint.IsDeleted && endpoint.GroupId == id));

        return Task.FromResult<IReadOnlyDictionary<Guid, int>>(counts);
    }
}

public sealed class InMemoryEndpointGroupRepository : IEndpointGroupRepository
{
    public List<EndpointGroup> AllGroups { get; } = [];

    public Task<EndpointGroup?> GetByIdAsync(
        Guid tenantId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(
            AllGroups.FirstOrDefault(group => group.TenantId == tenantId && group.Id == id));

    public Task<PagedResult<EndpointGroup>> ListAsync(
        Guid tenantId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var filtered = AllGroups
            .Where(group => group.TenantId == tenantId)
            .OrderBy(group => group.Name, StringComparer.Ordinal)
            .ThenBy(group => group.Id)
            .ToList();

        var totalItems = filtered.Count;
        var items = filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling(totalItems / (double)pageSize);

        return Task.FromResult(new PagedResult<EndpointGroup>(items, page, pageSize, totalItems, totalPages));
    }

    public Task<bool> NameExistsAsync(
        Guid tenantId,
        string normalizedName,
        Guid? excludeId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(
            AllGroups.Any(group =>
                group.TenantId == tenantId
                && group.NormalizedName == normalizedName
                && (!excludeId.HasValue || group.Id != excludeId.Value)));

    public void Add(EndpointGroup group) => AllGroups.Add(group);

    public void Remove(EndpointGroup group) => AllGroups.Remove(group);
}
