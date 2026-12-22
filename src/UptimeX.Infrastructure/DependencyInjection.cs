using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Repositories;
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
}
