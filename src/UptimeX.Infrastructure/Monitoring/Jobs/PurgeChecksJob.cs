using Microsoft.Extensions.Logging;
using Quartz;
using UptimeX.Application.Monitoring.Commands.PurgeOldChecks;

namespace UptimeX.Infrastructure.Monitoring.Jobs;

[DisallowConcurrentExecution]
public sealed class PurgeChecksJob(RetentionPurger purger, ILogger<PurgeChecksJob> logger) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        try
        {
            await purger.PurgeAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError("PurgeError ({ExceptionType})", exception.GetType().Name);
        }
    }
}
