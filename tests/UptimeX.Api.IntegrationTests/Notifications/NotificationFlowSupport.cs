using System.Net;
using System.Net.Http.Json;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Notifications;

internal static class NotificationFlowSupport
{
    public static async Task RepointAsync(HttpClient client, Guid id, string url)
    {
        var response = await client.PutAsJsonAsync($"/api/v1/endpoints/{id}", new
        {
            name = "api-pagamentos",
            url,
            method = "GET",
            intervalSeconds = 30,
            timeoutSeconds = 5,
            expectedStatusCodes = new[] { 200 }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task CyclesAsync(MonitoringTestHost host, int count)
    {
        for (var i = 0; i < count; i++)
        {
            host.Time.Advance(TimeSpan.FromSeconds(31));
            await host.RunCycleAsync();
        }
    }

    public static async Task<bool> AllInAsync(MonitoringTestHost host, Guid incidentId, int expected, string status, string? kind = null)
    {
        var ok = await MonitoringTestHost.WaitForAsync(async () =>
        {
            var rows = await host.GetNotificationsAsync(incidentId);
            return rows.Count(row => row.Status == status && (kind is null || row.Kind == kind)) == expected;
        });
        if (!ok)
        {
            var rows = await host.GetNotificationsAsync(incidentId);
            throw new Xunit.Sdk.XunitException(
                $"Esperado {expected} aviso(s) {kind} em {status}; encontrado: " +
                string.Join("; ", rows.Select(row => $"{row.Kind}/{row.Status}/tent={row.Attempts}/{row.FailureReason}")) +
                $" | enviados={host.Sender.Sent.Count} chamadas={host.Sender.Calls}");
        }

        return true;
    }
}
