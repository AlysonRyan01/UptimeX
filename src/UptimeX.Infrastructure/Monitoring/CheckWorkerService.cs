using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UptimeX.Application.Monitoring;
using UptimeX.Application.Monitoring.Commands.RunCheck;

namespace UptimeX.Infrastructure.Monitoring;

/// <summary>Pool de workers que consome a fila; falha de um item nunca derruba o worker.</summary>
public sealed class CheckWorkerService(
    CheckWorkQueue queue,
    IServiceScopeFactory scopeFactory,
    MonitoringOptions options,
    ILogger<CheckWorkerService> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workers = Enumerable.Range(0, options.MaxConcurrency)
            .Select(_ => Task.Run(() => RunWorkerAsync(stoppingToken), CancellationToken.None));
        return Task.WhenAll(workers);
    }

    private async Task RunWorkerAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var work in queue.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var handler = scope.ServiceProvider.GetRequiredService<RunCheckHandler>();
                    await handler.HandleAsync(work, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogError("CheckWorkerError ({ExceptionType})", exception.GetType().Name);
                }
                finally
                {
                    queue.Complete();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Encerramento normal.
        }
    }
}
