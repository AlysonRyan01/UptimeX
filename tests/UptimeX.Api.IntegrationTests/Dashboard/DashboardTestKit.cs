using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Npgsql;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Dashboard;

/// <summary>Um navegador conectado ao hub, contando os avisos recebidos.</summary>
public sealed class DashboardListener : IAsyncDisposable
{
    private int _messages;

    private DashboardListener(HubConnection connection) => Connection = connection;

    public HubConnection Connection { get; }

    public int Messages => Volatile.Read(ref _messages);

    public bool IsClosed => Connection.State == HubConnectionState.Disconnected;

    public static async Task<DashboardListener> ConnectAsync(
        WebApplicationFactory<Program> factory,
        Guid? tenantId = null,
        string? accessToken = null,
        string query = "")
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/dashboard"), options =>
            {
                options.SkipNegotiation = true;
                options.Transports = HttpTransportType.WebSockets;
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    var client = factory.Server.CreateWebSocketClient();
                    if (tenantId is { } tenant)
                    {
                        client.ConfigureRequest = (HttpRequest request) =>
                        {
                            request.Headers["X-Test-Tenant-Id"] = tenant.ToString();
                            request.Headers["X-Test-User-Id"] = Guid.NewGuid().ToString();
                        };
                    }

                    var parameters = accessToken is null ? query : $"access_token={accessToken}&{query}";
                    var uri = new UriBuilder(context.Uri) { Query = parameters }.Uri;
                    return await client.ConnectAsync(uri, cancellationToken);
                };
            })
            .Build();

        var listener = new DashboardListener(connection);
        connection.On("dashboardChanged", () => Interlocked.Increment(ref listener._messages));
        await connection.StartAsync();

        // O grupo é registrado logo depois do handshake.
        await Task.Delay(300);
        return listener;
    }

    /// <summary>Executa a ação e devolve quanto tempo o aviso levou para chegar.</summary>
    public async Task<TimeSpan> MeasureAsync(Func<Task> action)
    {
        // Deixa passar avisos anteriores e a janela de agrupamento.
        await Task.Delay(2500);
        var before = Messages;
        var watch = Stopwatch.StartNew();
        await action();
        Assert.True(
            await MonitoringTestHost.WaitForAsync(() => Task.FromResult(Messages > before), 10),
            "O aviso de mudança não chegou.");
        return watch.Elapsed;
    }

    public ValueTask DisposeAsync() => Connection.DisposeAsync();
}

internal static class DashboardSeed
{
    /// <summary>Insere verificações direto no banco, espaçadas de um segundo a partir de `newest` para trás.</summary>
    public static async Task ChecksAsync(
        string connectionString,
        Guid tenantId,
        Guid endpointId,
        DateTimeOffset newest,
        int count,
        int? responseTimeMs = 100)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO check_results (id, tenant_id, endpoint_id, origin, started_at_utc, duration_ms, is_success, status_code, response_time_ms)
            SELECT gen_random_uuid(), @tenant, @endpoint, 'Automatic', @newest - (n * interval '1 second'), 100, true, 200, @response
            FROM generate_series(0, @count - 1) AS n
            """,
            connection);
        command.Parameters.AddWithValue("tenant", tenantId);
        command.Parameters.AddWithValue("endpoint", endpointId);
        command.Parameters.AddWithValue("newest", newest);
        command.Parameters.AddWithValue("count", count);
        command.Parameters.AddWithValue("response", NpgsqlTypes.NpgsqlDbType.Integer, (object?)responseTimeMs ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }
}
