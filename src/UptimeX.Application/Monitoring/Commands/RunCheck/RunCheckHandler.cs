using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Notifications;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Monitoring.Commands.RunCheck;

/// <summary>Executa uma verificação, grava o resultado exatamente uma vez e atualiza o estado.</summary>
public sealed class RunCheckHandler(
    IEndpointRepository endpointRepository,
    IEndpointHealthRepository healthRepository,
    ICheckResultRepository checkResultRepository,
    IIncidentRepository incidentRepository,
    NotificationPlanner notificationPlanner,
    IEndpointProbe probe,
    IUnitOfWork unitOfWork,
    IDashboardNotifier dashboardNotifier,
    TimeProvider timeProvider,
    MonitoringOptions options,
    ILogger<RunCheckHandler>? logger = null)
{
    public async Task HandleAsync(CheckWork work, CancellationToken cancellationToken = default)
    {
        try
        {
            await RunAsync(work, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is ConcurrencyConflictException or UniqueConstraintViolationException)
        {
            // Outro encerramento (por exemplo, resolução manual) ganhou a corrida: a transação foi revertida.
            // A trava expira sozinha e o endpoint é verificado de novo, já com o incidente encerrado.
            logger?.LogWarning("CheckDiscardedConflict endpoint {EndpointId}", work.EndpointId);
        }
        catch (Exception exception)
        {
            logger?.LogError(
                "CheckInternalError endpoint {EndpointId} ({ExceptionType})",
                work.EndpointId,
                exception.GetType().Name);
            await RecordInternalErrorAsync(work);
        }
    }

    private async Task RunAsync(CheckWork work, CancellationToken cancellationToken)
    {
        var endpoint = await endpointRepository.GetByIdAsync(work.TenantId, work.EndpointId, cancellationToken);
        if (endpoint is null || !endpoint.IsActive)
        {
            await healthRepository.ReleaseLeaseAsync(work.EndpointId, work.LeaseToken, cancellationToken);
            return;
        }

        var startedAt = timeProvider.GetUtcNow();
        var outcome = await probe.ProbeAsync(
            endpoint.Url,
            endpoint.HttpMethod,
            TimeSpan.FromSeconds(endpoint.TimeoutSeconds),
            cancellationToken);

        if (!await healthRepository.IsCheckableAsync(work.EndpointId, cancellationToken))
        {
            await healthRepository.ReleaseLeaseAsync(work.EndpointId, work.LeaseToken, cancellationToken);
            return;
        }

        var result = BuildResult(endpoint, work, startedAt, outcome);
        await PersistAsync(work, result, cancellationToken);
    }

    private static CheckResult BuildResult(
        Endpoint endpoint,
        CheckWork work,
        DateTimeOffset startedAt,
        ProbeOutcome outcome)
    {
        if (outcome.Failure is { } failure)
        {
            return CheckResult.Failure(
                endpoint.TenantId,
                endpoint.Id,
                work.Origin,
                startedAt,
                outcome.DurationMs,
                failure,
                outcome.StatusCode,
                outcome.ResponseTimeMs);
        }

        if (outcome.StatusCode is not { } statusCode || outcome.ResponseTimeMs is not { } responseTime)
        {
            return CheckResult.Failure(
                endpoint.TenantId,
                endpoint.Id,
                work.Origin,
                startedAt,
                outcome.DurationMs,
                CheckFailureCategory.InternalError);
        }

        return endpoint.Evaluate(statusCode)
            ? CheckResult.Success(
                endpoint.TenantId,
                endpoint.Id,
                work.Origin,
                startedAt,
                outcome.DurationMs,
                statusCode,
                responseTime)
            : CheckResult.Failure(
                endpoint.TenantId,
                endpoint.Id,
                work.Origin,
                startedAt,
                outcome.DurationMs,
                CheckFailureCategory.UnexpectedStatusCode,
                statusCode,
                responseTime);
    }

    private async Task PersistAsync(CheckWork work, CheckResult result, CancellationToken cancellationToken)
    {
        var health = await healthRepository.GetAsync(work.TenantId, work.EndpointId, cancellationToken);
        if (health is null)
        {
            health = EndpointHealth.Create(work.EndpointId, work.TenantId);
            healthRepository.Add(health);
        }

        var previousState = health.State;
        checkResultRepository.Add(result);
        health.RecordResult(result, options.FailureThreshold);
        var incidentChange = await ApplyIncidentAsync(work, health, previousState, result, cancellationToken);
        health.ReleaseLease(work.LeaseToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        dashboardNotifier.Changed(work.TenantId);

        logger?.LogInformation(
            "CheckCompleted endpoint {EndpointId} origin {Origin} success {IsSuccess} category {Category} durationMs {DurationMs}",
            work.EndpointId,
            result.Origin,
            result.IsSuccess,
            result.FailureCategory,
            result.DurationMs);

        if (previousState != health.State)
        {
            logger?.LogInformation(
                "EndpointStateChanged endpoint {EndpointId} {Previous} -> {Current}",
                work.EndpointId,
                previousState,
                health.State);
        }

        if (incidentChange is { } change)
        {
            if (change.Status == IncidentStatus.Open)
            {
                logger?.LogInformation(
                    "IncidentOpened incident {IncidentId} endpoint {EndpointId}",
                    change.IncidentId,
                    work.EndpointId);
            }
            else
            {
                logger?.LogInformation(
                    "IncidentClosed incident {IncidentId} endpoint {EndpointId} status {Status}",
                    change.IncidentId,
                    work.EndpointId,
                    change.Status);
            }
        }
    }

    private readonly record struct IncidentChange(Guid IncidentId, IncidentStatus Status);

    /// <summary>Abre ou encerra o incidente na mesma unidade de trabalho da verificação (R1).</summary>
    private async Task<IncidentChange?> ApplyIncidentAsync(
        CheckWork work,
        EndpointHealth health,
        EndpointHealthState previousState,
        CheckResult result,
        CancellationToken cancellationToken)
    {
        if (previousState != EndpointHealthState.Offline && health.State == EndpointHealthState.Offline)
        {
            var incident = Incident.Open(
                work.TenantId,
                work.EndpointId,
                health.FailureStreakStartedAtUtc ?? result.StartedAtUtc,
                result.FailureMessage,
                timeProvider.GetUtcNow());
            incidentRepository.Add(incident);
            await notificationPlanner.OnIncidentOpenedAsync(incident, timeProvider.GetUtcNow(), cancellationToken);
            return new IncidentChange(incident.Id, incident.Status);
        }

        if (previousState == EndpointHealthState.Offline && health.State == EndpointHealthState.Online)
        {
            var open = await incidentRepository.GetOpenByEndpointAsync(work.TenantId, work.EndpointId, cancellationToken);
            if (open is not null && open.ResolveAutomatically(result.StartedAtUtc).IsSuccess)
            {
                await notificationPlanner.OnIncidentResolvedAsync(open, timeProvider.GetUtcNow(), cancellationToken);
                return new IncidentChange(open.Id, open.Status);
            }
        }

        return null;
    }

    private async Task RecordInternalErrorAsync(CheckWork work)
    {
        try
        {
            var result = CheckResult.Failure(
                work.TenantId,
                work.EndpointId,
                work.Origin,
                timeProvider.GetUtcNow(),
                0,
                CheckFailureCategory.InternalError);
            await PersistAsync(work, result, CancellationToken.None);
        }
        catch (Exception)
        {
            // Sem trava para liberar manualmente: ela expira sozinha e o endpoint é refeito.
        }
    }
}
