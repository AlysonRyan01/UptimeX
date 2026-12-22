using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Infrastructure.Persistence;

namespace UptimeX.Api.IntegrationTests.Monitoring;

[Collection("api")]
public sealed class CheckHistoryTests(DatabaseFixture fixture)
{
    private static async Task SeedAsync(MonitoringTestHost host, Guid tenant, Guid endpoint, params CheckResult[] results)
    {
        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CheckResults.AddRange(results);
        await db.SaveChangesAsync();
    }

    private static CheckResult Ok(Guid t, Guid e, DateTimeOffset at, int ms = 100, int code = 200) =>
        CheckResult.Success(t, e, CheckOrigin.Automatic, at, ms + 5, code, ms);

    private static CheckResult Fail(Guid t, Guid e, DateTimeOffset at, int code = 500) =>
        CheckResult.Failure(t, e, CheckOrigin.Automatic, at, 50, CheckFailureCategory.UnexpectedStatusCode, code, 50);

    [Fact]
    public async Task History_IsOrderedPaginatedFilteredAndSummarized()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        var now = host.Time.GetUtcNow();
        await SeedAsync(
            host, tenant, id,
            Ok(tenant, id, now.AddMinutes(-50), 100),
            Ok(tenant, id, now.AddMinutes(-40), 300),
            Fail(tenant, id, now.AddMinutes(-30), 500),
            Fail(tenant, id, now.AddMinutes(-20), 503),
            CheckResult.Failure(tenant, id, CheckOrigin.Automatic, now.AddMinutes(-10), 5000, CheckFailureCategory.Timeout));

        using var all = await host.GetChecksAsync(client, id);
        var root = all.RootElement;
        Assert.Equal(5, root.GetProperty("totalCount").GetInt32());
        var summary = root.GetProperty("summary");
        Assert.Equal(5, summary.GetProperty("total").GetInt32());
        Assert.Equal(2, summary.GetProperty("successes").GetInt32());
        Assert.Equal(3, summary.GetProperty("failures").GetInt32());
        Assert.Equal(40.0, summary.GetProperty("successRate").GetDouble());
        // média só das verificações com resposta: (100+300+50+50)/4
        Assert.Equal(125.0, summary.GetProperty("averageResponseTimeMs").GetDouble());
        var items = root.GetProperty("items");
        Assert.Equal("Timeout", items[0].GetProperty("failureCategory").GetString());

        using var failures = await host.GetChecksAsync(client, id, "?result=failure&pageSize=2&page=2");
        Assert.Equal(3, failures.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Single(failures.RootElement.GetProperty("items").EnumerateArray());

        using var code = await host.GetChecksAsync(client, id, "?statusCode=503");
        Assert.Equal(1, code.RootElement.GetProperty("totalCount").GetInt32());

        var from = Uri.EscapeDataString(now.AddMinutes(-45).ToString("O"));
        var to = Uri.EscapeDataString(now.AddMinutes(-25).ToString("O"));
        using var window = await host.GetChecksAsync(client, id, $"?from={from}&to={to}");
        Assert.Equal(2, window.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task EmptyHistory_ReturnsEmptyItemsAndNullRates()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");

        using var doc = await host.GetChecksAsync(client, id);

        Assert.Empty(doc.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(0, doc.RootElement.GetProperty("summary").GetProperty("total").GetInt32());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, doc.RootElement.GetProperty("summary").GetProperty("successRate").ValueKind);
    }

    [Theory]
    [InlineData("?result=banana")]
    [InlineData("?statusCode=99")]
    [InlineData("?statusCode=600")]
    [InlineData("?pageSize=101")]
    [InlineData("?page=0")]
    [InlineData("?from=2030-01-02T00:00:00Z&to=2030-01-01T00:00:00Z")]
    [InlineData("?from=2000-01-01T00:00:00Z")]
    public async Task InvalidFilters_Return400(string query)
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");

        var response = await client.GetAsync($"/api/v1/endpoints/{id}/checks{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task HundredThousandChecks_AreQueriedWithinOneSecond()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        var client = host.ClientFor(tenant);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");

        await using (var connection = new NpgsqlConnection(host.ConnectionString))
        {
            await connection.OpenAsync();
            await using var insert = new NpgsqlCommand(
                """
                INSERT INTO check_results (id, tenant_id, endpoint_id, origin, started_at_utc, duration_ms, is_success, status_code, response_time_ms)
                SELECT gen_random_uuid(), @t, @e, 'Automatic', now() - (g * interval '20 seconds'), 100, (g % 5 <> 0), 200, 80
                FROM generate_series(1, 100000) g
                """,
                connection);
            insert.CommandTimeout = 120;
            insert.Parameters.AddWithValue("t", tenant);
            insert.Parameters.AddWithValue("e", id);
            await insert.ExecuteNonQueryAsync();
        }

        await client.GetAsync($"/api/v1/endpoints/{id}/checks"); // aquecimento
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var response = await client.GetAsync($"/api/v1/endpoints/{id}/checks?result=failure&pageSize=50");
        watch.Stop();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"Demorou {watch.Elapsed}");
        using var doc = await response.ReadJsonDocumentAsync();
        Assert.Equal(20000, doc.RootElement.GetProperty("totalCount").GetInt32());
    }
}
