using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UptimeX.Domain.Repositories;

namespace UptimeX.Infrastructure.Realtime;

/// <summary>Encerra as conexões locais cuja sessão foi revogada ou expirou (logout, redefinição de senha).</summary>
public sealed class DashboardConnectionMonitor(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<DashboardConnectionMonitor> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);

    private readonly ConcurrentDictionary<string, Connection> _connections = new();

    private sealed record Connection(Guid UserId, Guid SessionId, HubCallerContext Context);

    public void Track(HubCallerContext context)
    {
        // Só o esquema JWT tem sessão; os esquemas de desenvolvimento e de teste não têm o que revogar.
        if (Guid.TryParse(context.User?.FindFirst("sub")?.Value, out var userId)
            && Guid.TryParse(context.User?.FindFirst("sid")?.Value, out var sessionId))
        {
            _connections[context.ConnectionId] = new Connection(userId, sessionId, context);
        }
    }

    public void Forget(string connectionId) => _connections.TryRemove(connectionId, out _);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await AbortInactiveAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("DashboardSessionCheckFailed ({ExceptionType})", exception.GetType().Name);
            }
        }
    }

    private async Task AbortInactiveAsync(CancellationToken cancellationToken)
    {
        if (_connections.IsEmpty)
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var sessions = scope.ServiceProvider.GetRequiredService<ISessionRepository>();
        foreach (var (connectionId, connection) in _connections)
        {
            if (!await sessions.IsActiveAsync(
                    connection.SessionId,
                    connection.UserId,
                    timeProvider.GetUtcNow(),
                    cancellationToken))
            {
                Forget(connectionId);
                connection.Context.Abort();
            }
        }
    }
}
