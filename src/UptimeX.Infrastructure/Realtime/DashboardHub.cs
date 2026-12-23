using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace UptimeX.Infrastructure.Realtime;

/// <summary>Canal somente servidor → cliente. Não expõe métodos: o grupo vem do token, nunca do cliente.</summary>
[Authorize]
public sealed class DashboardHub(DashboardConnectionMonitor monitor) : Hub
{
    public const string Path = "/hubs/dashboard";
    public const string ChangedMessage = "dashboardChanged";

    public static string GroupFor(Guid tenantId) => $"tenant:{tenantId:N}";

    public override async Task OnConnectedAsync()
    {
        if (!Guid.TryParse(Context.User?.FindFirst("tenant_id")?.Value, out var tenantId) || tenantId == Guid.Empty)
        {
            Context.Abort();
            return;
        }

        monitor.Track(Context);
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(tenantId));
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        monitor.Forget(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
