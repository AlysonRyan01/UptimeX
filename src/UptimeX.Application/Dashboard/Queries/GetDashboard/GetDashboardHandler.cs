using FluentValidation;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Dashboard.Dtos;
using UptimeX.Application.Incidents.Dtos;
using UptimeX.Application.Incidents.Queries.GetAvailability;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Dashboard.Queries.GetDashboard;

public sealed record GetDashboardQuery(string? Period);

public sealed class GetDashboardQueryValidator : AbstractValidator<GetDashboardQuery>
{
    public const string DefaultPeriod = "24h";

    public static readonly IReadOnlyDictionary<string, TimeSpan> Periods = new Dictionary<string, TimeSpan>
    {
        [DefaultPeriod] = TimeSpan.FromHours(24),
        ["7d"] = TimeSpan.FromDays(7),
        ["30d"] = TimeSpan.FromDays(30)
    };

    public GetDashboardQueryValidator()
    {
        RuleFor(query => query.Period)
            .Must(period => period is null || Periods.ContainsKey(period))
            .OverridePropertyName("period")
            .WithMessage("Período inválido. Use 24h, 7d ou 30d.");
    }
}

public sealed class GetDashboardHandler(
    GetDashboardQueryValidator validator,
    IEndpointRepository endpointRepository,
    ICheckResultRepository checkResultRepository,
    IIncidentRepository incidentRepository,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public const int ActiveIncidentLimit = 10;
    public const int RecentCheckLimit = 20;

    public async Task<Result<DashboardDto>> HandleAsync(
        GetDashboardQuery query,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(query, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<DashboardDto>(validationError);
        }

        var tenantId = currentUser.TenantId;
        var period = query.Period ?? GetDashboardQueryValidator.DefaultPeriod;
        var now = timeProvider.GetUtcNow();
        var from = now - GetDashboardQueryValidator.Periods[period];

        var counts = await endpointRepository.CountByStateAsync(tenantId, cancellationToken);
        var availability = await incidentRepository.GetAvailabilityAsync(tenantId, null, from, now, now, cancellationToken);
        var average = await checkResultRepository.GetAverageResponseTimeAsync(tenantId, from, now, cancellationToken);
        var incidents = await incidentRepository.ListAsync(
            tenantId,
            new IncidentListFilter(IsOpen: true, EndpointId: null, From: null, To: null),
            page: 1,
            ActiveIncidentLimit,
            cancellationToken);
        var checks = await checkResultRepository.ListRecentAsync(tenantId, RecentCheckLimit, cancellationToken);

        var activeIncidents = incidents.Items
            .Select(view =>
            {
                var incident = IncidentDto.FromView(view, now);
                return new ActiveIncidentDto(
                    incident.Id,
                    incident.EndpointId,
                    incident.EndpointName,
                    incident.StartedAt,
                    incident.DurationSeconds,
                    incident.FailureMessage,
                    incident.MonitoringPaused);
            })
            .ToList();

        var recentChecks = checks
            .Select(view => new RecentCheckDto(
                view.Check.Id,
                view.Check.EndpointId,
                view.EndpointName,
                view.Check.StartedAtUtc,
                view.Check.IsSuccess,
                view.Check.StatusCode,
                view.Check.ResponseTimeMs,
                view.Check.FailureMessage,
                view.Check.Origin))
            .ToList();

        return Result.Success(new DashboardDto(
            now,
            period,
            from,
            now,
            new EndpointCountsDto(counts.Total, counts.Online, counts.Offline, counts.Waiting, counts.Paused),
            AvailabilityMath.OrganizationPercent(availability),
            average is { } value ? Math.Round(value, 2, MidpointRounding.AwayFromZero) : null,
            incidents.Total,
            activeIncidents,
            recentChecks));
    }
}
