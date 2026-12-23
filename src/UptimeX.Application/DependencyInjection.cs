using Microsoft.Extensions.DependencyInjection;
using UptimeX.Application.Auth.Commands.ForgotPassword;
using UptimeX.Application.Auth.Commands.Login;
using UptimeX.Application.Auth.Commands.Logout;
using UptimeX.Application.Auth.Commands.Refresh;
using UptimeX.Application.Auth.Commands.Register;
using UptimeX.Application.Auth.Commands.ResetPassword;
using UptimeX.Application.Auth.Queries.GetMe;
using UptimeX.Application.Dashboard.Queries.GetDashboard;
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
using UptimeX.Application.Incidents.Commands.ResolveIncident;
using UptimeX.Application.Incidents.Commands.UpdateIncidentDescription;
using UptimeX.Application.Incidents.Queries.GetAvailability;
using UptimeX.Application.Incidents.Queries.GetIncident;
using UptimeX.Application.Incidents.Queries.ListIncidents;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Monitoring.Commands.PurgeOldChecks;
using UptimeX.Application.Monitoring.Commands.RunCheck;
using UptimeX.Application.Monitoring.Commands.RunManualCheck;
using UptimeX.Application.Monitoring.Queries.ListChecks;
using UptimeX.Application.Notifications;
using UptimeX.Application.Notifications.Commands.SetEndpointMuted;
using UptimeX.Application.Notifications.Commands.UpdatePreferences;
using UptimeX.Application.Notifications.Queries.GetPreferences;
using UptimeX.Application.Notifications.Queries.ListIncidentNotifications;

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

        services.AddScoped<RegisterValidator>();
        services.AddScoped<RegisterHandler>();
        services.AddScoped<LoginHandler>();
        services.AddScoped<GetMeHandler>();
        services.AddScoped<RefreshHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<ForgotPasswordValidator>();
        services.AddScoped<ForgotPasswordHandler>();
        services.AddScoped<ResetPasswordValidator>();
        services.AddScoped<ResetPasswordHandler>();

        services.AddScoped<RunCheckHandler>();
        services.AddScoped<RunManualCheckHandler>();
        services.AddScoped<CheckDispatcher>();
        services.AddScoped<RetentionPurger>();
        services.AddScoped<ListChecksQueryValidator>();
        services.AddScoped<ListChecksHandler>();

        services.AddScoped<ListIncidentsQueryValidator>();
        services.AddScoped<ListIncidentsHandler>();
        services.AddScoped<GetIncidentHandler>();
        services.AddScoped<GetAvailabilityQueryValidator>();
        services.AddScoped<GetEndpointAvailabilityHandler>();
        services.AddScoped<GetOrganizationAvailabilityHandler>();
        services.AddScoped<ResolveIncidentValidator>();
        services.AddScoped<ResolveIncidentHandler>();
        services.AddScoped<UpdateIncidentDescriptionValidator>();
        services.AddScoped<UpdateIncidentDescriptionHandler>();

        services.AddScoped<NotificationPlanner>();
        services.AddScoped<NotificationDelivery>();
        services.AddScoped<NotificationPublisher>();
        services.AddScoped<GetPreferencesHandler>();
        services.AddScoped<UpdatePreferencesValidator>();
        services.AddScoped<UpdatePreferencesHandler>();
        services.AddScoped<SetEndpointMutedHandler>();
        services.AddScoped<ListIncidentNotificationsHandler>();

        services.AddScoped<GetDashboardQueryValidator>();
        services.AddScoped<GetDashboardHandler>();

        return services;
    }
}
