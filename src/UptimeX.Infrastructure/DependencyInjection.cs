using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Repositories;
using UptimeX.Infrastructure.Persistence;
using UptimeX.Infrastructure.Persistence.Repositories;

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
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
