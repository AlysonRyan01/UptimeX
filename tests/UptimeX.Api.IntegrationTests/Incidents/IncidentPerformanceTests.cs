using System.Diagnostics;
using System.Net;
using Npgsql;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Incidents;

[Collection("api")]
public sealed class IncidentPerformanceTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task HundredThousandIncidents_ListAndOrganizationAvailability_AnswerUnderOneSecond()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var endpoints = new List<Guid>();
        for (var i = 0; i < 50; i++)
        {
            endpoints.Add(await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200"));
        }

        await using (var connection = new NpgsqlConnection(host.ConnectionString))
        {
            await connection.OpenAsync();
            await using var seed = new NpgsqlCommand(
                """
                UPDATE endpoints SET created_at_utc = now() - interval '400 days' WHERE tenant_id = @tenant;

                INSERT INTO incidents (id, tenant_id, endpoint_id, status, started_at_utc, ended_at_utc, failure_message, created_at_utc)
                SELECT gen_random_uuid(), @tenant, (@endpoints)[1 + (n % 50)], 'ResolvedAutomatically',
                       now() - (n * interval '5 minutes') - interval '2 minutes',
                       now() - (n * interval '5 minutes'),
                       'destino indisponível', now()
                FROM generate_series(1, 100000) AS n;

                INSERT INTO endpoint_pauses (id, tenant_id, endpoint_id, started_at_utc, ended_at_utc)
                SELECT gen_random_uuid(), @tenant, (@endpoints)[1 + (n % 50)],
                       now() - (n * interval '9 hours') - interval '1 hour',
                       now() - (n * interval '9 hours')
                FROM generate_series(1, 1000) AS n;

                ANALYZE incidents; ANALYZE endpoint_pauses;
                """,
                connection);
            seed.CommandTimeout = 120;
            seed.Parameters.AddWithValue("tenant", tenant);
            seed.Parameters.AddWithValue("endpoints", endpoints.ToArray());
            await seed.ExecuteNonQueryAsync();
        }

        var from = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-30).ToString("o"));
        var urls = new[]
        {
            "/api/v1/incidents?page=1&pageSize=20",
            "/api/v1/incidents?status=closed&page=500&pageSize=20",
            $"/api/v1/incidents/availability?from={from}"
        };

        foreach (var url in urls)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode); // aquecimento
            var watch = Stopwatch.StartNew();
            var response = await client.GetAsync(url);
            watch.Stop();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(watch.ElapsedMilliseconds < 1000, $"{url} levou {watch.ElapsedMilliseconds} ms");
        }
    }
}
