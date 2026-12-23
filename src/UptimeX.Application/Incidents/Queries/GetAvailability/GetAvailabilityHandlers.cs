using FluentValidation;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Incidents.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Incidents.Queries.GetAvailability;

public sealed record GetAvailabilityQuery(Guid? EndpointId, DateTimeOffset? From, DateTimeOffset? To);

public sealed class GetAvailabilityQueryValidator : AbstractValidator<GetAvailabilityQuery>
{
    public const int MaxPeriodDays = 366;

    public GetAvailabilityQueryValidator()
    {
        RuleFor(query => query).Custom((query, context) =>
        {
            if (query.From.HasValue && query.To.HasValue)
            {
                if (query.From > query.To)
                {
                    context.AddFailure("from", "A data inicial não pode ser posterior à data final.");
                }
                else if (query.To.Value - query.From.Value > TimeSpan.FromDays(MaxPeriodDays))
                {
                    context.AddFailure("from", $"O período não pode ser maior que {MaxPeriodDays} dias.");
                }
            }
        });
    }
}

internal static class AvailabilityMath
{
    public static double? Percent(long monitoredSeconds, long downtimeSeconds)
    {
        if (monitoredSeconds <= 0)
        {
            return null;
        }

        var value = 100d * (1d - (double)downtimeSeconds / monitoredSeconds);
        return Math.Round(Math.Clamp(value, 0d, 100d), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Média simples dos endpoints com tempo monitorado; nulo quando não há nenhum.</summary>
    public static double? OrganizationPercent(IEnumerable<EndpointAvailabilityRow> rows)
    {
        var considered = rows.Where(row => row.MonitoredSeconds > 0).ToList();
        return considered.Count == 0
            ? null
            : Math.Round(
                considered.Average(row => Percent(row.MonitoredSeconds, row.DowntimeSeconds)!.Value),
                2,
                MidpointRounding.AwayFromZero);
    }

    public static (DateTimeOffset From, DateTimeOffset To) Period(
        GetAvailabilityQuery query,
        DateTimeOffset now)
    {
        var to = query.To ?? now;
        var from = query.From ?? to.AddHours(-24);
        return (from, to);
    }
}

public sealed class GetEndpointAvailabilityHandler(
    GetAvailabilityQueryValidator validator,
    IEndpointRepository endpointRepository,
    IIncidentRepository incidentRepository,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<AvailabilityDto>> HandleAsync(
        GetAvailabilityQuery query,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(query, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<AvailabilityDto>(validationError);
        }

        var endpoint = query.EndpointId is { } id
            ? await endpointRepository.GetByIdAsync(currentUser.TenantId, id, cancellationToken)
            : null;
        if (endpoint is null)
        {
            return Result.Failure<AvailabilityDto>(Error.NotFound());
        }

        var now = timeProvider.GetUtcNow();
        var (from, to) = AvailabilityMath.Period(query, now);
        var rows = await incidentRepository.GetAvailabilityAsync(
            currentUser.TenantId, endpoint.Id, from, to, now, cancellationToken);
        var row = rows.FirstOrDefault();

        var monitored = row?.MonitoredSeconds ?? 0;
        var downtime = row?.DowntimeSeconds ?? 0;
        return Result.Success(
            new AvailabilityDto(from, to, AvailabilityMath.Percent(monitored, downtime), row?.IncidentCount ?? 0, downtime, monitored, null));
    }
}

public sealed class GetOrganizationAvailabilityHandler(
    GetAvailabilityQueryValidator validator,
    IIncidentRepository incidentRepository,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<AvailabilityDto>> HandleAsync(
        GetAvailabilityQuery query,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(query, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<AvailabilityDto>(validationError);
        }

        var now = timeProvider.GetUtcNow();
        var (from, to) = AvailabilityMath.Period(query, now);
        var rows = await incidentRepository.GetAvailabilityAsync(
            currentUser.TenantId, null, from, to, now, cancellationToken);

        var considered = rows.Where(row => row.MonitoredSeconds > 0).ToList();
        var percent = AvailabilityMath.OrganizationPercent(considered);

        return Result.Success(
            new AvailabilityDto(
                from,
                to,
                percent,
                considered.Sum(row => row.IncidentCount),
                considered.Sum(row => row.DowntimeSeconds),
                considered.Sum(row => row.MonitoredSeconds),
                considered.Count));
    }
}
