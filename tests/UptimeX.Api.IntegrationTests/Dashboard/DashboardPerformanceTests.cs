using System.Diagnostics;
using System.Net;
using Npgsql;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using Xunit.Abstractions;

namespace UptimeX.Api.IntegrationTests.Dashboard;

[Collection("api")]
public sealed class DashboardPerformanceTests(DatabaseFixture fixture, ITestOutputHelper output)
{
    [Fact]
    public async Task With100EndpointsAndAMillionChecks_The30DayViewLoadsUnder2Seconds()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var now = host.Time.GetUtcNow();
        for (var i = 0; i < 100; i++)
        {
            var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
            await host.SetEndpointCreatedAsync(id, now.AddDays(-40));
        }

        await using (var connection = new NpgsqlConnection(host.ConnectionString))
        {
            await connection.OpenAsync();
            await using var seed = new NpgsqlCommand(
                """
                INSERT INTO check_results (id, tenant_id, endpoint_id, origin, started_at_utc, duration_ms, is_success, status_code, response_time_ms)
                SELECT gen_random_uuid(), @tenant, e.id, 'Automatic', @now - (n * interval '259 seconds'), 100, true, 200, 100
                FROM endpoints e CROSS JOIN generate_series(1, 10000) AS n
                WHERE e.tenant_id = @tenant
                """,
                connection)
            { CommandTimeout = 300 };
            seed.Parameters.AddWithValue("tenant", tenant);
            seed.Parameters.AddWithValue("now", now);
            Assert.Equal(1_000_000, await seed.ExecuteNonQueryAsync());
            await using var analyze = new NpgsqlCommand("VACUUM ANALYZE", connection) { CommandTimeout = 300 };
            await analyze.ExecuteNonQueryAsync();
        }

        var timings = new List<TimeSpan>();
        for (var i = 0; i < 10; i++)
        {
            var watch = Stopwatch.StartNew();
            var response = await client.GetAsync("/api/v1/dashboard?period=30d");
            timings.Add(watch.Elapsed);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        output.WriteLine("Tempos (ms): " + string.Join(", ", timings.Select(time => (int)time.TotalMilliseconds)));
        Assert.True(timings.Order().ElementAt(8) < TimeSpan.FromSeconds(2), string.Join(", ", timings));
    }
}
