using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using Npgsql;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;
using static UptimeX.Api.IntegrationTests.Notifications.NotificationFlowSupport;

namespace UptimeX.Api.IntegrationTests.Notifications;

[Collection("api")]
public sealed class NotificationPerformanceTests(DatabaseFixture fixture, RabbitMqFixture rabbit)
{
    [Fact]
    public async Task ThousandRecipients_AreProcessedWithinFiveMinutes()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, rabbit: rabbit);
        var tenant = Guid.NewGuid();
        await host.CreateUserAsync(tenant, "Primeiro", "5511900000000");
        await using (var connection = new NpgsqlConnection(host.ConnectionString))
        {
            await connection.OpenAsync();
            await using var seed = new NpgsqlCommand(
                """
                INSERT INTO users (id, organization_id, name, email, normalized_email, whatsapp_number, password_hash, is_active,
                                   failed_login_count, created_at_utc, updated_at_utc)
                SELECT gen_random_uuid(), @tenant, 'Usuario ' || g, 'u' || g || '@exemplo.com', 'U' || g || '@EXEMPLO.COM',
                       '55119' || lpad(g::text, 8, '0'), 'hash', true, 0, now(), now()
                FROM generate_series(1, 999) g
                """,
                connection);
            seed.Parameters.AddWithValue("tenant", tenant);
            await seed.ExecuteNonQueryAsync();
        }

        var client = host.ClientFor(tenant);
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");
        var stopwatch = Stopwatch.StartNew();
        await host.RunCycleAsync();
        await CyclesAsync(host, 2);
        var incident = await host.GetOpenIncidentIdAsync(id);

        var done = await MonitoringTestHost.WaitForAsync(
            async () => (await host.GetNotificationsAsync(incident)).Count(row => row.Status == "Sent") == 1000,
            timeoutSeconds: 300);
        stopwatch.Stop();

        Assert.True(done, $"apenas {(await host.GetNotificationsAsync(incident)).Count(row => row.Status == "Sent")} enviados");
        Assert.True(stopwatch.Elapsed < TimeSpan.FromMinutes(5), $"levou {stopwatch.Elapsed}");
        Assert.Equal(1000, host.Sender.Sent.Select(item => item.Number).Distinct().Count());
    }

    [Fact]
    public async Task ClaimQuery_StaysFastWithAHundredThousandHistoricRows()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var tenant = Guid.NewGuid();
        await using (var connection = new NpgsqlConnection(host.ConnectionString))
        {
            await connection.OpenAsync();
            await using var seed = new NpgsqlCommand(
                """
                INSERT INTO notifications (id, tenant_id, incident_id, user_id, kind, status, attempts, next_attempt_at_utc, created_at_utc, sent_at_utc)
                SELECT gen_random_uuid(), @tenant, gen_random_uuid(), gen_random_uuid(), 'Open', 'Sent', 1, now(), now(), now()
                FROM generate_series(1, 100000)
                """,
                connection);
            seed.Parameters.AddWithValue("tenant", tenant);
            await seed.ExecuteNonQueryAsync();

            await using var analyze = new NpgsqlCommand("ANALYZE notifications", connection);
            await analyze.ExecuteNonQueryAsync();
        }

        using var scope = host.Factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<UptimeX.Domain.Repositories.INotificationRepository>();
        await repository.ClaimPublishableAsync(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(-5), 100); // aquece a conexão e o plano
        var stopwatch = Stopwatch.StartNew();
        var claimed = await repository.ClaimPublishableAsync(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(-5), 100);
        stopwatch.Stop();

        Assert.Empty(claimed);
        Assert.True(stopwatch.ElapsedMilliseconds < 100, $"levou {stopwatch.ElapsedMilliseconds} ms");
    }
}
