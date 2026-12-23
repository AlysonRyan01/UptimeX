using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Realtime;

public static class RealtimeConfiguration
{
    public const string RedisConnectionKey = "Redis:ConnectionString";
}

public static class RealtimeServiceCollectionExtensions
{
    /// <summary>Dashboard em tempo real (feature 006). Com Redis configurado, funciona entre várias instâncias.</summary>
    public static IServiceCollection AddRealtime(this IServiceCollection services, IConfiguration configuration)
    {
        var signalR = services.AddSignalR();
        var redis = configuration[RealtimeConfiguration.RedisConnectionKey];
        if (!string.IsNullOrWhiteSpace(redis))
        {
            signalR.AddStackExchangeRedis(redis, options =>
            {
                options.Configuration.AbortOnConnectFail = false;
                options.Configuration.ChannelPrefix = RedisChannel.Literal("uptimex");
            });
        }

        services.AddSingleton<SignalRDashboardNotifier>();
        services.AddSingleton<IDashboardNotifier>(provider => provider.GetRequiredService<SignalRDashboardNotifier>());
        services.AddHostedService(provider => provider.GetRequiredService<SignalRDashboardNotifier>());
        services.AddSingleton<DashboardConnectionMonitor>();
        services.AddHostedService(provider => provider.GetRequiredService<DashboardConnectionMonitor>());

        return services;
    }
}
