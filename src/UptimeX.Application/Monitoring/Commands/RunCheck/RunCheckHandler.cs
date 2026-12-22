using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Monitoring.Commands.RunCheck;

/// <summary>Executa uma verificação, grava o resultado exatamente uma vez e atualiza o estado.</summary>
public sealed class RunCheckHandler(
    IEndpointRepository endpointRepository,
    IEndpointHealthRepository healthRepository,
    ICheckResultRepository checkResultRepository,
    IEndpointProbe probe,
    IUnitOfWork unitOfWork,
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
        health.ReleaseLease(work.LeaseToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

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
