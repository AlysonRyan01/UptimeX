using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class EndpointHealthRepository(AppDbContext dbContext) : IEndpointHealthRepository
{
    // Uma única instrução atômica: seleciona vencidos com SKIP LOCKED e grava a trava + o início agendado.
    private const string ClaimDueSql = """
        WITH due AS (
            SELECT e.id, e.tenant_id, e.timeout_seconds
            FROM endpoints e
            LEFT JOIN endpoint_health h ON h.endpoint_id = e.id
            WHERE e.is_active AND NOT e.is_deleted
              AND (h.lease_until_utc IS NULL OR h.lease_until_utc <= @now)
              AND (h.last_scheduled_started_at_utc IS NULL
                   OR h.last_scheduled_started_at_utc + (e.interval_seconds * interval '1 second') <= @now)
            ORDER BY COALESCE(h.last_scheduled_started_at_utc, e.created_at_utc)
            LIMIT @limit
            FOR UPDATE OF e SKIP LOCKED
        )
        INSERT INTO endpoint_health
            (endpoint_id, tenant_id, state, consecutive_failures,
             last_scheduled_started_at_utc, lease_until_utc, lease_token)
        SELECT id, tenant_id, 'Waiting', 0, @now,
               @now + ((timeout_seconds + @grace) * interval '1 second'), gen_random_uuid()
        FROM due
        ON CONFLICT (endpoint_id) DO UPDATE SET
            last_scheduled_started_at_utc = EXCLUDED.last_scheduled_started_at_utc,
            lease_until_utc = EXCLUDED.lease_until_utc,
            lease_token = EXCLUDED.lease_token
        RETURNING endpoint_id, tenant_id, lease_token
        """;

    private const string ManualClaimSql = """
        INSERT INTO endpoint_health
            (endpoint_id, tenant_id, state, consecutive_failures, lease_until_utc, lease_token)
        VALUES (@id, @tenant, 'Waiting', 0, @until, @token)
        ON CONFLICT (endpoint_id) DO UPDATE SET
            lease_until_utc = EXCLUDED.lease_until_utc,
            lease_token = EXCLUDED.lease_token
        WHERE endpoint_health.lease_until_utc IS NULL OR endpoint_health.lease_until_utc <= @now
        """;

    public Task<EndpointHealth?> GetAsync(
        Guid tenantId,
        Guid endpointId,
        CancellationToken cancellationToken = default) =>
        dbContext.EndpointHealth.FirstOrDefaultAsync(
            health => health.EndpointId == endpointId && health.TenantId == tenantId,
            cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, EndpointHealth>> GetByEndpointIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> endpointIds,
        CancellationToken cancellationToken = default)
    {
        if (endpointIds.Count == 0)
        {
            return new Dictionary<Guid, EndpointHealth>();
        }

        var ids = endpointIds.ToList();
        return await dbContext.EndpointHealth
            .AsNoTracking()
            .Where(health => health.TenantId == tenantId && ids.Contains(health.EndpointId))
            .ToDictionaryAsync(health => health.EndpointId, cancellationToken);
    }

    public void Add(EndpointHealth health) => dbContext.EndpointHealth.Add(health);

    public async Task<IReadOnlyList<ClaimedCheck>> ClaimDueAsync(
        DateTimeOffset now,
        int limit,
        int leaseGraceSeconds,
        CancellationToken cancellationToken = default)
    {
        var connection = await OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(ClaimDueSql, connection);
        command.Parameters.Add(new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now.UtcDateTime });
        command.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = limit });
        command.Parameters.Add(new NpgsqlParameter("grace", NpgsqlDbType.Integer) { Value = leaseGraceSeconds });

        var claimed = new List<ClaimedCheck>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            claimed.Add(new ClaimedCheck(reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2)));
        }

        return claimed;
    }

    public async Task<Guid?> TryClaimManualAsync(
        Guid tenantId,
        Guid endpointId,
        DateTimeOffset now,
        int leaseSeconds,
        CancellationToken cancellationToken = default)
    {
        var token = Guid.NewGuid();
        var connection = await OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(ManualClaimSql, connection);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = endpointId });
        command.Parameters.Add(new NpgsqlParameter("tenant", NpgsqlDbType.Uuid) { Value = tenantId });
        command.Parameters.Add(new NpgsqlParameter("token", NpgsqlDbType.Uuid) { Value = token });
        command.Parameters.Add(new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now.UtcDateTime });
        command.Parameters.Add(new NpgsqlParameter("until", NpgsqlDbType.TimestampTz)
        {
            Value = now.UtcDateTime.AddSeconds(leaseSeconds)
        });

        var affected = await command.ExecuteNonQueryAsync(cancellationToken);
        return affected > 0 ? token : null;
    }

    public async Task ReleaseLeaseAsync(
        Guid endpointId,
        Guid leaseToken,
        CancellationToken cancellationToken = default) =>
        await dbContext.EndpointHealth
            .Where(health => health.EndpointId == endpointId && health.LeaseToken == leaseToken)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(health => health.LeaseUntilUtc, (DateTimeOffset?)null)
                    .SetProperty(health => health.LeaseToken, (Guid?)null),
                cancellationToken);

    public Task<bool> IsCheckableAsync(Guid endpointId, CancellationToken cancellationToken = default) =>
        dbContext.Endpoints
            .AsNoTracking()
            .AnyAsync(endpoint => endpoint.Id == endpointId && endpoint.IsActive, cancellationToken);

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        return connection;
    }
}
