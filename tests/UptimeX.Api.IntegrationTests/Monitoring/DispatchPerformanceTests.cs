using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Domain.Repositories;

namespace UptimeX.Api.IntegrationTests.Monitoring;

[Collection("api")]
public sealed class DispatchPerformanceTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task ClaimingDueEndpoints_WithOneThousandActive_IsFast_AndSteadyStateQueryIsCheap()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        await using (var connection = new NpgsqlConnection(host.ConnectionString))
        {
            await connection.OpenAsync();
            await using var insert = new NpgsqlCommand(
                """
                INSERT INTO endpoints (id, tenant_id, name, url, http_method, interval_seconds, timeout_seconds,
                                       expected_status_codes, is_active, is_deleted, created_at_utc, updated_at_utc)
                SELECT gen_random_uuid(), gen_random_uuid(), 'ep-' || g, 'https://example.com/' || g, 'GET', 300, 30,
                       ARRAY[200], true, false, now(), now()
                FROM generate_series(1, 1000) g
                """,
                connection);
            await insert.ExecuteNonQueryAsync();
        }

        using var scope = host.Factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IEndpointHealthRepository>();
        var now = host.Time.GetUtcNow();

        await repository.ClaimDueAsync(now, 10, 30); // aquecimento
        var watch = Stopwatch.StartNew();
        var claimed = await repository.ClaimDueAsync(now, 1000, 30);
        watch.Stop();
        Assert.Equal(990, claimed.Count);
        Assert.True(watch.ElapsedMilliseconds < 500, $"Reivindicação de 1.000 demorou {watch.ElapsedMilliseconds} ms");

        watch.Restart();
        var none = await repository.ClaimDueAsync(now, 1000, 30);
        watch.Stop();
        Assert.Empty(none);
        Assert.True(watch.ElapsedMilliseconds < 50, $"Consulta de vencidos demorou {watch.ElapsedMilliseconds} ms");
    }
}

[Collection("api")]
public sealed class SchedulingPrecisionLoadTests(DatabaseFixture fixture)
{
    // Teste de carga manual (~80 s): rode com `--filter SchedulingPrecision` removendo o Skip.
    [Fact(Skip = "Carga manual: 1.000 endpoints por ~80 s com relógio real")]
    public async Task OneThousandEndpoints_AreCheckedWithinTenSecondsOfTheInterval()
    {
        await using var host = await MonitoringTestHost.CreateAsync(
            fixture,
            new Dictionary<string, string?> { ["Monitoring:Enabled"] = "true" });
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using (var insert = new NpgsqlCommand(
            $"""
            INSERT INTO endpoints (id, tenant_id, name, url, http_method, interval_seconds, timeout_seconds,
                                   expected_status_codes, is_active, is_deleted, created_at_utc, updated_at_utc)
            SELECT gen_random_uuid(), gen_random_uuid(), 'ep-' || g, '{host.Target.BaseUrl}/status/200', 'GET', 30, 10,
                   ARRAY[200], true, false, now(), now()
            FROM generate_series(1, 1000) g
            """,
            connection))
        {
            await insert.ExecuteNonQueryAsync();
        }

        await Task.Delay(TimeSpan.FromSeconds(80));

        await using var query = new NpgsqlCommand(
            """
            WITH d AS (
              SELECT extract(epoch FROM started_at_utc - lag(started_at_utc) OVER (PARTITION BY endpoint_id ORDER BY started_at_utc)) AS gap
              FROM check_results)
            SELECT count(gap), percentile_cont(0.95) WITHIN GROUP (ORDER BY abs(gap - 30)), max(abs(gap - 30)) FROM d WHERE gap IS NOT NULL
            """,
            connection);
        await using var reader = await query.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        var samples = reader.GetInt64(0);
        var p95 = reader.GetDouble(1);
        var max = reader.GetDouble(2);
        Console.WriteLine($"PRECISAO samples={samples} p95Desvio={p95:F2}s max={max:F2}s");
        Assert.True(samples > 1000, $"amostras insuficientes: {samples}");
        Assert.True(p95 <= 10, $"p95 do desvio {p95:F2}s");
    }
}
