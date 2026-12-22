using Microsoft.Extensions.Logging;
using Quartz;
using UptimeX.Application.Monitoring;

namespace UptimeX.Infrastructure.Monitoring.Jobs;

[DisallowConcurrentExecution]
public sealed class DispatchChecksJob(CheckDispatcher dispatcher, ILogger<DispatchChecksJob> logger) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        try
        {
            await dispatcher.DispatchAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError("DispatchError ({ExceptionType})", exception.GetType().Name);
        }
    }
}
