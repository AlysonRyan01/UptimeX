using UptimeX.Application.Abstractions;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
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

public sealed class FakeDashboardNotifier : IDashboardNotifier
{
    public List<Guid> Tenants { get; } = [];

    public void Changed(Guid tenantId) => Tenants.Add(tenantId);
}

public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class InMemoryEndpointRepository : IEndpointRepository
{
    public List<Endpoint> AllEndpoints { get; } = [];

    public EndpointStateCounts StateCounts { get; set; } = new(0, 0, 0, 0);

    public Task<EndpointStateCounts> CountByStateAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        Task.FromResult(StateCounts);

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
        EndpointHealthState? state = null,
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

public sealed class InMemoryEndpointHealthRepository : IEndpointHealthRepository
{
    public List<EndpointHealth> All { get; } = [];

    public List<(Guid EndpointId, Guid Token)> Released { get; } = [];

    public List<ClaimedCheck> NextClaims { get; } = [];

    public bool ManualClaimAvailable { get; set; } = true;

    public bool Checkable { get; set; } = true;

    public Task<EndpointHealth?> GetAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default) =>
        Task.FromResult(All.FirstOrDefault(item => item.TenantId == tenantId && item.EndpointId == endpointId));

    public Task<IReadOnlyDictionary<Guid, EndpointHealth>> GetByEndpointIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> endpointIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, EndpointHealth>>(
            All.Where(item => item.TenantId == tenantId && endpointIds.Contains(item.EndpointId))
                .ToDictionary(item => item.EndpointId));

    public void Add(EndpointHealth health) => All.Add(health);

    public Task<IReadOnlyList<ClaimedCheck>> ClaimDueAsync(
        DateTimeOffset now,
        int limit,
        int leaseGraceSeconds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ClaimedCheck>>(NextClaims.Take(limit).ToList());

    public Task<Guid?> TryClaimManualAsync(
        Guid tenantId,
        Guid endpointId,
        DateTimeOffset now,
        int leaseSeconds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<Guid?>(ManualClaimAvailable ? Guid.NewGuid() : null);

    public Task ReleaseLeaseAsync(Guid endpointId, Guid leaseToken, CancellationToken cancellationToken = default)
    {
        Released.Add((endpointId, leaseToken));
        return Task.CompletedTask;
    }

    public Task<bool> IsCheckableAsync(Guid endpointId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Checkable);
}

public sealed class InMemoryCheckResultRepository : ICheckResultRepository
{
    public List<CheckResult> All { get; } = [];

    public void Add(CheckResult result) => All.Add(result);

    /// <summary>Janela pedida na última média, para conferir o período.</summary>
    public (DateTimeOffset From, DateTimeOffset To) AveragedPeriod { get; private set; }

    public Task<double?> GetAverageResponseTimeAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default)
    {
        AveragedPeriod = (from, to);
        return Task.FromResult(All
            .Where(item => item.TenantId == tenantId && item.StartedAtUtc >= from && item.StartedAtUtc <= to)
            .Average(item => (double?)item.ResponseTimeMs));
    }

    public Task<IReadOnlyList<RecentCheckView>> ListRecentAsync(
        Guid tenantId,
        int take,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<RecentCheckView>>(All
            .Where(item => item.TenantId == tenantId)
            .OrderByDescending(item => item.StartedAtUtc)
            .Take(take)
            .Select(item => new RecentCheckView(item, "endpoint"))
            .ToList());

    public Task<CheckHistoryPage> ListAsync(
        Guid tenantId,
        Guid endpointId,
        CheckHistoryFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = All.Where(item => item.TenantId == tenantId && item.EndpointId == endpointId);
        if (filter.From.HasValue)
        {
            query = query.Where(item => item.StartedAtUtc >= filter.From.Value);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(item => item.StartedAtUtc <= filter.To.Value);
        }

        if (filter.IsSuccess.HasValue)
        {
            query = query.Where(item => item.IsSuccess == filter.IsSuccess.Value);
        }

        if (filter.StatusCode.HasValue)
        {
            query = query.Where(item => item.StatusCode == filter.StatusCode.Value);
        }

        var list = query.OrderByDescending(item => item.StartedAtUtc).ToList();
        var withResponse = list.Where(item => item.ResponseTimeMs.HasValue).ToList();
        return Task.FromResult(
            new CheckHistoryPage(
                list.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
                list.Count,
                list.Count(item => item.IsSuccess),
                withResponse.Count == 0 ? null : withResponse.Average(item => item.ResponseTimeMs!.Value)));
    }

    public int PurgeBatches { get; private set; }

    public Task<int> PurgeOlderThanAsync(DateTimeOffset cutoff, int batchSize, CancellationToken cancellationToken = default)
    {
        PurgeBatches++;
        var expired = All.Where(item => item.StartedAtUtc < cutoff).Take(batchSize).ToList();
        foreach (var item in expired)
        {
            All.Remove(item);
        }

        return Task.FromResult(expired.Count);
    }
}

public sealed class FakeEndpointProbe : IEndpointProbe
{
    public ProbeOutcome Outcome { get; set; } = new(200, 120, 125, null);

    public Exception? Throw { get; set; }

    public int Calls { get; private set; }

    public Task<ProbeOutcome> ProbeAsync(
        string url,
        EndpointHttpMethod method,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        if (Throw is not null)
        {
            throw Throw;
        }

        return Task.FromResult(Outcome);
    }
}

public sealed class FakeCheckQueue : ICheckQueue
{
    public List<CheckWork> Items { get; } = [];

    public int Capacity { get; set; } = 10;

    public int FreeCapacity => Capacity - Items.Count;

    public bool TryEnqueue(CheckWork work)
    {
        if (FreeCapacity <= 0)
        {
            return false;
        }

        Items.Add(work);
        return true;
    }
}

public sealed class InMemoryIncidentRepository : IIncidentRepository
{
    public List<Incident> All { get; } = [];

    /// <summary>Endpoints usados para montar as visões (nome e situação ativa).</summary>
    public InMemoryEndpointRepository? Endpoints { get; set; }

    public Dictionary<Guid, string> UserNames { get; } = [];

    public void Add(Incident incident) => All.Add(incident);

    public Task<Incident?> GetByIdAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(All.FirstOrDefault(item => item.TenantId == tenantId && item.Id == id));

    public Task<Incident?> GetOpenByEndpointAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default) =>
        Task.FromResult(All.FirstOrDefault(item =>
            item.TenantId == tenantId && item.EndpointId == endpointId && item.IsOpen));

    public Task<IncidentView?> GetViewAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(All.Where(item => item.TenantId == tenantId && item.Id == id).Select(ToView).FirstOrDefault());

    public Task<IncidentViewPage> ListAsync(
        Guid tenantId,
        IncidentListFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = All.Where(item => item.TenantId == tenantId);
        if (filter.EndpointId.HasValue)
        {
            query = query.Where(item => item.EndpointId == filter.EndpointId.Value);
        }

        if (filter.IsOpen.HasValue)
        {
            query = query.Where(item => item.IsOpen == filter.IsOpen.Value);
        }

        if (filter.From.HasValue)
        {
            query = query.Where(item => item.EndedAtUtc is null || item.EndedAtUtc >= filter.From.Value);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(item => item.StartedAtUtc <= filter.To.Value);
        }

        var ordered = query.OrderByDescending(item => item.StartedAtUtc).ThenByDescending(item => item.Id).ToList();
        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).Select(ToView).ToList();
        return Task.FromResult(new IncidentViewPage(items, ordered.Count));
    }

    public List<EndpointAvailabilityRow> AvailabilityRows { get; } = [];

    public Task<IReadOnlyList<EndpointAvailabilityRow>> GetAvailabilityAsync(
        Guid tenantId,
        Guid? endpointId,
        DateTimeOffset from,
        DateTimeOffset to,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<EndpointAvailabilityRow>>(
            AvailabilityRows.Where(row => endpointId is null || row.EndpointId == endpointId).ToList());

    private IncidentView ToView(Incident incident)
    {
        var endpoint = Endpoints?.AllEndpoints.FirstOrDefault(item => item.Id == incident.EndpointId);
        string? resolver = incident.ResolvedByUserId is { } userId && UserNames.TryGetValue(userId, out var name) ? name : null;
        return new IncidentView(incident, endpoint?.Name ?? "endpoint", endpoint?.IsActive ?? true, resolver);
    }
}

public sealed class InMemoryEndpointPauseRepository : IEndpointPauseRepository
{
    public List<EndpointPause> All { get; } = [];

    public void Add(EndpointPause pause) => All.Add(pause);

    public Task<EndpointPause?> GetOpenAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default) =>
        Task.FromResult(All.FirstOrDefault(item =>
            item.TenantId == tenantId && item.EndpointId == endpointId && item.EndedAtUtc is null));
}
