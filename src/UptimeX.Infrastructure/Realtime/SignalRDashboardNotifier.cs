using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Realtime;

/// <summary>
/// Agrupa rajadas: o primeiro aviso sai na hora e depois no máximo um a cada 2 s por organização.
/// Um aviso pendente nunca é descartado pelo agrupamento.
/// </summary>
public sealed class SignalRDashboardNotifier(
    IHubContext<DashboardHub> hub,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<SignalRDashboardNotifier> logger) : BackgroundService, IDashboardNotifier
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(200);

    private readonly ConcurrentDictionary<Guid, bool> _pending = new();
    private readonly Dictionary<Guid, long> _lastSent = [];

    public void Changed(Guid tenantId) => _pending[tenantId] = true;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!environment.IsDevelopment()
            && string.IsNullOrWhiteSpace(configuration[RealtimeConfiguration.RedisConnectionKey]))
        {
            logger.LogWarning("Redis:ConnectionString vazio: o dashboard em tempo real só funciona com uma instância.");
        }

        using var timer = new PeriodicTimer(Tick);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            foreach (var tenantId in _pending.Keys)
            {
                if (_lastSent.TryGetValue(tenantId, out var sent) && Stopwatch.GetElapsedTime(sent) < Window)
                {
                    continue;
                }

                _pending.TryRemove(tenantId, out _);
                _lastSent[tenantId] = Stopwatch.GetTimestamp();
                _ = SendAsync(tenantId, stoppingToken);
            }
        }
    }

    private async Task SendAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        try
        {
            await hub.Clients
                .Group(DashboardHub.GroupFor(tenantId))
                .SendAsync(DashboardHub.ChangedMessage, cancellationToken);
        }
        catch (Exception exception)
        {
            // O painel também consulta periodicamente; basta registrar.
            logger.LogWarning("DashboardNotifyFailed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
