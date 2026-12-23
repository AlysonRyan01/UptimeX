using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class CheckResultRepository(AppDbContext dbContext) : ICheckResultRepository
{
    public void Add(CheckResult result) => dbContext.CheckResults.Add(result);

    public Task<double?> GetAverageResponseTimeAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default) =>
        dbContext.CheckResults
            .AsNoTracking()
            .Where(result => result.TenantId == tenantId
                && result.StartedAtUtc >= from
                && result.StartedAtUtc <= to
                // O filtro global de Endpoints já remove os excluídos.
                && dbContext.Endpoints.Any(endpoint => endpoint.Id == result.EndpointId && endpoint.TenantId == tenantId))
            .AverageAsync(result => (double?)result.ResponseTimeMs, cancellationToken);

    public async Task<IReadOnlyList<RecentCheckView>> ListRecentAsync(
        Guid tenantId,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.CheckResults
            .AsNoTracking()
            .Where(result => result.TenantId == tenantId)
            .Join(
                dbContext.Endpoints.AsNoTracking().Where(endpoint => endpoint.TenantId == tenantId),
                result => result.EndpointId,
                endpoint => endpoint.Id,
                (result, endpoint) => new { Check = result, endpoint.Name })
            .OrderByDescending(row => row.Check.StartedAtUtc)
            .ThenByDescending(row => row.Check.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        return rows.Select(row => new RecentCheckView(row.Check, row.Name)).ToList();
    }

    public async Task<CheckHistoryPage> ListAsync(
        Guid tenantId,
        Guid endpointId,
        CheckHistoryFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.CheckResults
            .AsNoTracking()
            .Where(result => result.TenantId == tenantId && result.EndpointId == endpointId);

        if (filter.From.HasValue)
        {
            query = query.Where(result => result.StartedAtUtc >= filter.From.Value);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(result => result.StartedAtUtc <= filter.To.Value);
        }

        if (filter.IsSuccess.HasValue)
        {
            query = query.Where(result => result.IsSuccess == filter.IsSuccess.Value);
        }

        if (filter.StatusCode.HasValue)
        {
            query = query.Where(result => result.StatusCode == filter.StatusCode.Value);
        }

        var summary = await query
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Total = group.Count(),
                Successes = group.Count(result => result.IsSuccess),
                Average = group.Average(result => (double?)result.ResponseTimeMs)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var items = await query
            .OrderByDescending(result => result.StartedAtUtc)
            .ThenByDescending(result => result.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new CheckHistoryPage(
            items,
            summary?.Total ?? 0,
            summary?.Successes ?? 0,
            summary?.Average);
    }

    public async Task<int> PurgeOlderThanAsync(
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = new NpgsqlCommand(
            """
            DELETE FROM check_results WHERE id IN (
                SELECT id FROM check_results WHERE started_at_utc < @cutoff LIMIT @batch)
            """,
            connection);
        command.Parameters.Add(new NpgsqlParameter("cutoff", NpgsqlDbType.TimestampTz) { Value = cutoff.UtcDateTime });
        command.Parameters.Add(new NpgsqlParameter("batch", NpgsqlDbType.Integer) { Value = batchSize });
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
