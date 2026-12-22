using Microsoft.Extensions.Logging;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Monitoring.Commands.PurgeOldChecks;

/// <summary>Remove verificações mais antigas que a retenção, em lotes; nunca altera o estado dos endpoints.</summary>
public sealed class RetentionPurger(
    ICheckResultRepository checkResultRepository,
    TimeProvider timeProvider,
    MonitoringOptions options,
    ILogger<RetentionPurger>? logger = null)
{
    public const int BatchSize = 10_000;

    public async Task<int> PurgeAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = timeProvider.GetUtcNow().AddDays(-options.RetentionDays);
        var total = 0;
        int deleted;
        do
        {
            deleted = await checkResultRepository.PurgeOlderThanAsync(cutoff, BatchSize, cancellationToken);
            total += deleted;
        }
        while (deleted >= BatchSize && !cancellationToken.IsCancellationRequested);

        logger?.LogInformation("ChecksPurged {Count}", total);
        return total;
    }
}
