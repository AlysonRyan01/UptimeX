using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Repositories;
using Quartz;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Notifications;
using UptimeX.Infrastructure.Monitoring;
using UptimeX.Infrastructure.Monitoring.Jobs;
using UptimeX.Infrastructure.Notifications;
using UptimeX.Infrastructure.Persistence;
using UptimeX.Infrastructure.Persistence.Repositories;
using UptimeX.Infrastructure.Security;

namespace UptimeX.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'Default' não configurada.");
        }

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IEndpointRepository, EndpointRepository>();
        services.AddScoped<IEndpointGroupRepository, EndpointGroupRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<IEndpointHealthRepository, EndpointHealthRepository>();
        services.AddScoped<ICheckResultRepository, CheckResultRepository>();
        services.AddScoped<IIncidentRepository, IncidentRepository>();
        services.AddScoped<IEndpointPauseRepository, EndpointPauseRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationPreferenceRepository, NotificationPreferenceRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IPasswordHasher, PasswordHasherAdapter>();

        return services;
    }

    public static IServiceCollection AddAuthInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var accessTokenMinutes = configuration.GetValue("Auth:AccessTokenMinutes", 15);
        services.AddSingleton(new JwtSettings(
            configuration["Jwt:Issuer"] ?? string.Empty,
            configuration["Jwt:Audience"] ?? string.Empty,
            configuration["Jwt:Key"] ?? string.Empty,
            accessTokenMinutes));
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        services.Configure<EvolutionOptions>(configuration.GetSection(EvolutionOptions.SectionName));
        var evolutionEnabled = configuration.GetValue<bool>("Evolution:Enabled");

        if (evolutionEnabled)
        {
            services.AddSingleton<PasswordResetQueue>();
            services.AddHttpClient<EvolutionApiClient>((provider, client) =>
            {
                var baseUrl = configuration["Evolution:BaseUrl"];
                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    throw new InvalidOperationException("Evolution:BaseUrl não configurada.");
                }

                client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
                client.Timeout = TimeSpan.FromSeconds(15);
            });
            services.AddSingleton<IPasswordResetNotifier, PasswordResetNotifier>();
            services.AddHostedService<PasswordResetDeliveryService>();
        }
        else
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "Evolution:Enabled deve ser true fora do ambiente Development.");
            }

            services.AddSingleton<IPasswordResetNotifier, DevelopmentPasswordResetNotifier>();
        }

        return services;
    }

    public static IServiceCollection AddMonitoring(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var options = new MonitoringOptions();
        configuration.GetSection(MonitoringOptions.SectionName).Bind(options);
        options.Validate();

        if (options.AllowPrivateDestinations
            && !environment.IsDevelopment()
            && !environment.IsEnvironment("Testing"))
        {
            throw new InvalidOperationException(
                "Monitoring:AllowPrivateDestinations só pode ser true em Development ou Testing.");
        }

        services.AddSingleton(options);
        services.AddSingleton<IEndpointProbe, HttpEndpointProbe>();
        services.AddSingleton(new CheckWorkQueue(options.MaxConcurrency * 2));
        services.AddSingleton<ICheckQueue>(provider => provider.GetRequiredService<CheckWorkQueue>());

        if (!options.Enabled)
        {
            return services;
        }

        services.AddHostedService<CheckWorkerService>();
        services.AddQuartz(quartz =>
        {
            quartz.UseInMemoryStore();

            var dispatchKey = new JobKey("dispatch-checks");
            quartz.AddJob<DispatchChecksJob>(job => job.WithIdentity(dispatchKey));
            quartz.AddTrigger(trigger => trigger
                .ForJob(dispatchKey)
                .WithIdentity("dispatch-checks-trigger")
                .StartNow()
                .WithSimpleSchedule(schedule => schedule
                    .WithInterval(TimeSpan.FromSeconds(options.DispatchIntervalSeconds))
                    .RepeatForever()));

            var purgeKey = new JobKey("purge-checks");
            quartz.AddJob<PurgeChecksJob>(job => job.WithIdentity(purgeKey));
            quartz.AddTrigger(trigger => trigger
                .ForJob(purgeKey)
                .WithIdentity("purge-checks-daily")
                .WithCronSchedule("0 0 3 * * ?"));
            quartz.AddTrigger(trigger => trigger
                .ForJob(purgeKey)
                .WithIdentity("purge-checks-boot")
                .StartAt(DateTimeOffset.UtcNow.AddSeconds(30)));
        });
        services.AddQuartzHostedService(quartz => quartz.WaitForJobsToComplete = true);

        return services;
    }
    /// <summary>Notificações (feature 005): fila RabbitMQ, remetente de WhatsApp e, quando habilitado, publicador e consumidor.</summary>
    public static IServiceCollection AddNotifications(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var options = new NotificationOptions();
        configuration.GetSection(NotificationOptions.SectionName).Bind(options);

        if (!options.Enabled && !environment.IsDevelopment())
        {
            throw new InvalidOperationException("Notifications:Enabled deve ser true fora do ambiente Development.");
        }

        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton(options);
        services.AddSingleton(new NotificationSettings(
            TimeSpan.FromMinutes(options.RetryWindowMinutes),
            TimeSpan.FromSeconds(options.MaxBackoffSeconds),
            TimeSpan.FromMinutes(options.RepublishAfterMinutes)));
        services.AddSingleton<INotificationQueue, RabbitMqNotificationQueue>();

        if (configuration.GetValue<bool>("Evolution:Enabled"))
        {
            services.AddScoped<IWhatsAppSender, EvolutionWhatsAppSender>();
        }
        else
        {
            services.AddScoped<IWhatsAppSender, DisabledWhatsAppSender>();
        }

        if (!options.Enabled)
        {
            return services;
        }

        if (string.IsNullOrWhiteSpace(configuration[$"{RabbitMqOptions.SectionName}:Host"]))
        {
            throw new InvalidOperationException("RabbitMq:Host não configurado.");
        }

        services.AddHostedService<NotificationConsumerService>();
        services.AddQuartz(quartz =>
        {
            quartz.UseInMemoryStore();

            var publishKey = new JobKey("publish-notifications");
            quartz.AddJob<PublishNotificationsJob>(job => job.WithIdentity(publishKey));
            quartz.AddTrigger(trigger => trigger
                .ForJob(publishKey)
                .WithIdentity("publish-notifications-trigger")
                .StartNow()
                .WithSimpleSchedule(schedule => schedule
                    .WithInterval(TimeSpan.FromSeconds(Math.Max(1, options.PublishIntervalSeconds)))
                    .RepeatForever()));
        });
        services.AddQuartzHostedService(quartz => quartz.WaitForJobsToComplete = true);

        return services;
    }
}
