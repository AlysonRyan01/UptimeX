using Microsoft.Extensions.DependencyInjection;
using UptimeX.Application.EndpointGroups.Commands.CreateGroup;
using UptimeX.Application.EndpointGroups.Commands.DeleteGroup;
using UptimeX.Application.EndpointGroups.Commands.UpdateGroup;
using UptimeX.Application.EndpointGroups.Queries.ListGroups;
using UptimeX.Application.Endpoints.Commands.CreateEndpoint;
using UptimeX.Application.Endpoints.Commands.DeleteEndpoint;
using UptimeX.Application.Endpoints.Commands.SetEndpointStatus;
using UptimeX.Application.Endpoints.Commands.UpdateEndpoint;
using UptimeX.Application.Endpoints.Queries.GetEndpointById;
using UptimeX.Application.Endpoints.Queries.ListEndpoints;

namespace UptimeX.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<CreateEndpointValidator>();
        services.AddScoped<CreateEndpointHandler>();
        services.AddScoped<ListEndpointsQueryValidator>();
        services.AddScoped<ListEndpointsHandler>();
        services.AddScoped<GetEndpointByIdHandler>();
        services.AddScoped<UpdateEndpointValidator>();
        services.AddScoped<UpdateEndpointHandler>();
        services.AddScoped<SetEndpointStatusValidator>();
        services.AddScoped<SetEndpointStatusHandler>();
        services.AddScoped<DeleteEndpointHandler>();

        services.AddScoped<CreateGroupValidator>();
        services.AddScoped<CreateGroupHandler>();
        services.AddScoped<UpdateGroupValidator>();
        services.AddScoped<UpdateGroupHandler>();
        services.AddScoped<ListGroupsQueryValidator>();
        services.AddScoped<ListGroupsHandler>();
        services.AddScoped<DeleteGroupHandler>();

        return services;
    }
}
