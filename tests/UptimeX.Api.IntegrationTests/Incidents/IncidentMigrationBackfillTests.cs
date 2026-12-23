using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Infrastructure.Persistence;

namespace UptimeX.Api.IntegrationTests.Incidents;

[Collection("api")]
public sealed class IncidentMigrationBackfillTests(DatabaseFixture fixture)
{
    private const string PreviousMigration = "20261222222242_AddMonitoring";

    [Fact]
    public async Task Migration_BackfillsOpenIncidentsPausesAndFailureStreak()
    {
        var connectionString = await fixture.CreateIsolatedDatabaseAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using var context = new AppDbContext(options);
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync(PreviousMigration);

        var tenant = Guid.NewGuid();
        var offlineActive = Guid.NewGuid();
        var offlineInactive = Guid.NewGuid();
        var inactiveOnline = Guid.NewGuid();
        var deletedOffline = Guid.NewGuid();
        var onlineWithFailures = Guid.NewGuid();
        var firstFailure = DateTimeOffset.UtcNow.AddMinutes(-30);

        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync();
            await InsertEndpointAsync(connection, tenant, offlineActive, active: true, deleted: false);
            await InsertEndpointAsync(connection, tenant, offlineInactive, active: false, deleted: false);
            await InsertEndpointAsync(connection, tenant, inactiveOnline, active: false, deleted: false);
            await InsertEndpointAsync(connection, tenant, deletedOffline, active: false, deleted: true);
            await InsertEndpointAsync(connection, tenant, onlineWithFailures, active: true, deleted: false);

            await InsertHealthAsync(connection, tenant, offlineActive, "Offline", 3, firstFailure.AddMinutes(10), firstFailure.AddMinutes(10));
            await InsertHealthAsync(connection, tenant, offlineInactive, "Offline", 3, firstFailure.AddMinutes(5), firstFailure.AddMinutes(5));
            await InsertHealthAsync(connection, tenant, inactiveOnline, "Online", 0, firstFailure, firstFailure);
            await InsertHealthAsync(connection, tenant, deletedOffline, "Offline", 3, firstFailure, firstFailure);
            await InsertHealthAsync(connection, tenant, onlineWithFailures, "Waiting", 1, firstFailure, null);
        }

        await migrator.MigrateAsync();

        await using var verify = new NpgsqlConnection(connectionString);
        await verify.OpenAsync();

        Assert.Equal(1, await ScalarAsync(verify, $"SELECT count(*) FROM incidents WHERE endpoint_id = '{offlineActive}' AND status = 'Open'"));
        Assert.Equal(1, await ScalarAsync(verify, $"SELECT count(*) FROM incidents WHERE endpoint_id = '{offlineInactive}' AND status = 'Open'"));
        Assert.Equal(0, await ScalarAsync(verify, $"SELECT count(*) FROM incidents WHERE endpoint_id IN ('{inactiveOnline}', '{deletedOffline}', '{onlineWithFailures}')"));
        Assert.Equal(2, await ScalarAsync(verify, "SELECT count(*) FROM incidents"));

        // O incidente começa na última verificação registrada da sequência de falhas (melhor aproximação).
        Assert.Equal(1, await ScalarAsync(verify, $"SELECT count(*) FROM incidents WHERE endpoint_id = '{offlineActive}' AND started_at_utc <= now()"));

        Assert.Equal(1, await ScalarAsync(verify, $"SELECT count(*) FROM endpoint_pauses WHERE endpoint_id = '{offlineInactive}' AND ended_at_utc IS NULL"));
        Assert.Equal(1, await ScalarAsync(verify, $"SELECT count(*) FROM endpoint_pauses WHERE endpoint_id = '{inactiveOnline}' AND ended_at_utc IS NULL"));
        Assert.Equal(0, await ScalarAsync(verify, $"SELECT count(*) FROM endpoint_pauses WHERE endpoint_id IN ('{offlineActive}', '{deletedOffline}', '{onlineWithFailures}')"));

        Assert.Equal(1, await ScalarAsync(verify, $"SELECT count(*) FROM endpoint_health WHERE endpoint_id = '{onlineWithFailures}' AND failure_streak_started_at_utc IS NOT NULL"));
        Assert.Equal(0, await ScalarAsync(verify, $"SELECT count(*) FROM endpoint_health WHERE endpoint_id = '{inactiveOnline}' AND failure_streak_started_at_utc IS NOT NULL"));
    }

    private static async Task<long> ScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task InsertEndpointAsync(NpgsqlConnection connection, Guid tenant, Guid id, bool active, bool deleted)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO endpoints (id, tenant_id, name, url, http_method, interval_seconds, timeout_seconds,
                                   expected_status_codes, is_active, is_deleted, deleted_at_utc, created_at_utc, updated_at_utc)
            VALUES (@id, @tenant, @name, 'https://example.com/', 'GET', 60, 10, ARRAY[200], @active, @deleted,
                    CASE WHEN @deleted THEN now() ELSE NULL END, now() - interval '1 day', now() - interval '1 hour')
            """,
            connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("tenant", tenant);
        command.Parameters.AddWithValue("name", $"ep-{id:N}"[..10]);
        command.Parameters.AddWithValue("active", active);
        command.Parameters.AddWithValue("deleted", deleted);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task InsertHealthAsync(
        NpgsqlConnection connection,
        Guid tenant,
        Guid endpointId,
        string state,
        int failures,
        DateTimeOffset lastCheck,
        DateTimeOffset? stateChanged)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO endpoint_health (endpoint_id, tenant_id, state, consecutive_failures, last_check_started_at_utc,
                                         last_check_succeeded, last_failure_message, last_state_changed_at_utc)
            VALUES (@id, @tenant, @state, @failures, @last, @succeeded, @message, @changed)
            """,
            connection);
        command.Parameters.AddWithValue("id", endpointId);
        command.Parameters.AddWithValue("tenant", tenant);
        command.Parameters.AddWithValue("state", state);
        command.Parameters.AddWithValue("failures", failures);
        command.Parameters.AddWithValue("last", lastCheck);
        command.Parameters.AddWithValue("succeeded", failures == 0);
        command.Parameters.AddWithValue("message", failures > 0 ? "destino indisponível" : DBNull.Value);
        command.Parameters.AddWithValue("changed", (object?)stateChanged ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }
}
