using Npgsql;
using NpgsqlTypes;
using Microsoft.EntityFrameworkCore;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class IncidentRepository(AppDbContext dbContext) : IIncidentRepository
{
    public void Add(Incident incident) => dbContext.Incidents.Add(incident);

    public Task<Incident?> GetByIdAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Incidents.FirstOrDefaultAsync(
            incident => incident.TenantId == tenantId && incident.Id == id,
            cancellationToken);

    public Task<Incident?> GetOpenByEndpointAsync(
        Guid tenantId,
        Guid endpointId,
        CancellationToken cancellationToken = default) =>
        dbContext.Incidents.FirstOrDefaultAsync(
            incident => incident.TenantId == tenantId
                && incident.EndpointId == endpointId
                && incident.Status == IncidentStatus.Open,
            cancellationToken);

    public async Task<IncidentView?> GetViewAsync(Guid tenantId, Guid id, CancellationToken cancellationToken = default)
    {
        var incident = await dbContext.Incidents
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.TenantId == tenantId && item.Id == id, cancellationToken);

        return incident is null ? null : (await ToViewsAsync(tenantId, [incident], cancellationToken))[0];
    }

    public async Task<IncidentViewPage> ListAsync(
        Guid tenantId,
        IncidentListFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Incidents.AsNoTracking().Where(incident => incident.TenantId == tenantId);

        if (filter.EndpointId.HasValue)
        {
            query = query.Where(incident => incident.EndpointId == filter.EndpointId.Value);
        }

        if (filter.IsOpen == true)
        {
            query = query.Where(incident => incident.Status == IncidentStatus.Open);
        }
        else if (filter.IsOpen == false)
        {
            query = query.Where(incident => incident.Status != IncidentStatus.Open);
        }

        if (filter.From.HasValue)
        {
            query = query.Where(incident => incident.EndedAtUtc == null || incident.EndedAtUtc >= filter.From.Value);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(incident => incident.StartedAtUtc <= filter.To.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(incident => incident.StartedAtUtc)
            .ThenByDescending(incident => incident.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new IncidentViewPage(await ToViewsAsync(tenantId, items, cancellationToken), total);
    }

    private async Task<IReadOnlyList<IncidentView>> ToViewsAsync(
        Guid tenantId,
        IReadOnlyList<Incident> incidents,
        CancellationToken cancellationToken)
    {
        // O nome do endpoint vem sem filtro de exclusão: o histórico de endpoints excluídos é preservado.
        var endpointIds = incidents.Select(incident => incident.EndpointId).Distinct().ToList();
        var endpoints = await dbContext.Endpoints
            .AsNoTracking()
            .Where(endpoint => endpoint.TenantId == tenantId && endpointIds.Contains(endpoint.Id))
            .Select(endpoint => new { endpoint.Id, endpoint.Name, endpoint.IsActive })
            .ToDictionaryAsync(endpoint => endpoint.Id, cancellationToken);

        var userIds = incidents
            .Where(incident => incident.ResolvedByUserId.HasValue)
            .Select(incident => incident.ResolvedByUserId!.Value)
            .Distinct()
            .ToList();
        var users = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users
                .AsNoTracking()
                .Where(user => user.OrganizationId == tenantId && userIds.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);

        return incidents
            .Select(incident =>
            {
                endpoints.TryGetValue(incident.EndpointId, out var endpoint);
                string? resolver = incident.ResolvedByUserId is { } userId && users.TryGetValue(userId, out var name)
                    ? name
                    : null;
                return new IncidentView(incident, endpoint?.Name ?? string.Empty, endpoint?.IsActive ?? false, resolver);
            })
            .ToList();
    }

    private const string AvailabilitySql = """
        WITH win AS (
            SELECT e.id,
                   GREATEST(@from, e.created_at_utc) AS ws,
                   LEAST(@to, COALESCE(e.deleted_at_utc, @now)) AS we
            FROM endpoints e
            WHERE e.tenant_id = @tenant
              AND e.is_deleted = false
              AND (@endpoint::uuid IS NULL OR e.id = @endpoint::uuid)
        ),
        monitored AS (
            SELECT w.id, w.ws, w.we,
                   EXTRACT(EPOCH FROM (w.we - w.ws))
                   - COALESCE((
                       SELECT SUM(GREATEST(0, EXTRACT(EPOCH FROM (
                                  LEAST(COALESCE(p.ended_at_utc, @now), w.we) - GREATEST(p.started_at_utc, w.ws)))))
                       FROM endpoint_pauses p
                       WHERE p.tenant_id = @tenant AND p.endpoint_id = w.id), 0) AS seconds
            FROM win w
            WHERE w.we > w.ws
        ),
        downtime AS (
            SELECT m.id,
                   COUNT(*) AS incident_count,
                   COALESCE(SUM(
                       GREATEST(0, EXTRACT(EPOCH FROM (ov.ie - ov.is_)))
                       - COALESCE(pz.paused, 0)), 0) AS seconds
            FROM monitored m
            JOIN incidents i
              ON i.tenant_id = @tenant AND i.endpoint_id = m.id
             AND i.started_at_utc <= m.we
             AND COALESCE(i.ended_at_utc, @now) >= m.ws
            CROSS JOIN LATERAL (
                SELECT GREATEST(i.started_at_utc, m.ws) AS is_,
                       LEAST(COALESCE(i.ended_at_utc, @now), m.we) AS ie) ov
            LEFT JOIN LATERAL (
                SELECT SUM(GREATEST(0, EXTRACT(EPOCH FROM (
                           LEAST(COALESCE(p.ended_at_utc, @now), ov.ie) - GREATEST(p.started_at_utc, ov.is_))))) AS paused
                FROM endpoint_pauses p
                WHERE p.tenant_id = @tenant AND p.endpoint_id = m.id) pz ON true
            GROUP BY m.id
        )
        SELECT m.id AS "EndpointId",
               CAST(ROUND(m.seconds) AS bigint) AS "MonitoredSeconds",
               CAST(ROUND(COALESCE(d.seconds, 0)) AS bigint) AS "DowntimeSeconds",
               CAST(COALESCE(d.incident_count, 0) AS integer) AS "IncidentCount"
        FROM monitored m
        LEFT JOIN downtime d ON d.id = m.id
        WHERE m.seconds > 0
        """;

    public async Task<IReadOnlyList<EndpointAvailabilityRow>> GetAvailabilityAsync(
        Guid tenantId,
        Guid? endpointId,
        DateTimeOffset from,
        DateTimeOffset to,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.Database
            .SqlQueryRaw<AvailabilityRaw>(
                AvailabilitySql,
                new NpgsqlParameter("tenant", NpgsqlDbType.Uuid) { Value = tenantId },
                new NpgsqlParameter("endpoint", NpgsqlDbType.Uuid) { Value = (object?)endpointId ?? DBNull.Value },
                new NpgsqlParameter("from", NpgsqlDbType.TimestampTz) { Value = from.ToUniversalTime() },
                new NpgsqlParameter("to", NpgsqlDbType.TimestampTz) { Value = to.ToUniversalTime() },
                new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now.ToUniversalTime() })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new EndpointAvailabilityRow(row.EndpointId, row.MonitoredSeconds, row.DowntimeSeconds, row.IncidentCount))
            .ToList();
    }

    private sealed class AvailabilityRaw
    {
        public Guid EndpointId { get; set; }

        public long MonitoredSeconds { get; set; }

        public long DowntimeSeconds { get; set; }

        public int IncidentCount { get; set; }
    }
}
