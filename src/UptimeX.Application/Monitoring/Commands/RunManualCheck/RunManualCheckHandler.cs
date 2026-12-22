using UptimeX.Application.Abstractions;
using UptimeX.Domain.Common;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Monitoring.Commands.RunManualCheck;

public sealed record RunManualCheckCommand(Guid EndpointId);

/// <summary>"Verificar agora": aceita o pedido e entrega a execução aos workers, sem duplicar execução em andamento.</summary>
public sealed class RunManualCheckHandler(
    IEndpointRepository endpointRepository,
    IEndpointHealthRepository healthRepository,
    ICheckQueue queue,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    MonitoringOptions options)
{
    public static readonly Error InProgress = Error.Conflict(
        "check_in_progress",
        "Já existe uma verificação deste endpoint em andamento. Aguarde a conclusão.");

    public static readonly Error Paused = Error.Conflict(
        "endpoint_paused",
        "O endpoint está desativado. Reative-o para verificar agora.");

    public async Task<Result> HandleAsync(
        RunManualCheckCommand command,
        CancellationToken cancellationToken = default)
    {
        var endpoint = await endpointRepository.GetByIdAsync(
            currentUser.TenantId,
            command.EndpointId,
            cancellationToken);

        if (endpoint is null)
        {
            return Result.Failure(Error.NotFound());
        }

        if (!endpoint.IsActive)
        {
            return Result.Failure(Paused);
        }

        var leaseSeconds = endpoint.TimeoutSeconds + options.LeaseGraceSeconds;
        var token = await healthRepository.TryClaimManualAsync(
            endpoint.TenantId,
            endpoint.Id,
            timeProvider.GetUtcNow(),
            leaseSeconds,
            cancellationToken);

        if (token is null)
        {
            return Result.Failure(InProgress);
        }

        if (!queue.TryEnqueue(new CheckWork(endpoint.Id, endpoint.TenantId, token.Value, CheckOrigin.Manual)))
        {
            await healthRepository.ReleaseLeaseAsync(endpoint.Id, token.Value, cancellationToken);
            return Result.Failure(InProgress);
        }

        return Result.Success();
    }
}
