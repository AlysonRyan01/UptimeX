using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using UptimeX.Application.Notifications;

namespace UptimeX.Infrastructure.Notifications;

/// <summary>Consome a fila e entrega cada aviso. Reconecta sozinho quando o broker cai; nunca derruba o host.</summary>
public sealed class NotificationConsumerService(
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqOptions> options,
    ILogger<NotificationConsumerService> logger) : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning("NotificationConsumerError ({ExceptionType})", exception.GetType().Name);
            }

            try
            {
                await Task.Delay(ReconnectDelay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        await using var connection = await RabbitMqConnection.CreateFactory(settings)
            .CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await RabbitMqConnection.DeclareQueueAsync(channel, settings.Queue, stoppingToken);
        await channel.BasicQosAsync(0, 8, false, stoppingToken);

        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.ConnectionShutdownAsync += (_, _) =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, args) => HandleAsync(channel, args, stoppingToken);
        await channel.BasicConsumeAsync(settings.Queue, autoAck: false, consumer, stoppingToken);
        logger.LogInformation("NotificationConsumerStarted");

        await using var registration = stoppingToken.Register(() => closed.TrySetCanceled(stoppingToken));
        await closed.Task;
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken stoppingToken)
    {
        var acknowledged = false;
        try
        {
            if (Guid.TryParse(Encoding.UTF8.GetString(args.Body.Span), out var notificationId))
            {
                using var scope = scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<NotificationDelivery>()
                    .DeliverAsync(notificationId, stoppingToken);
            }

            await channel.BasicAckAsync(args.DeliveryTag, false, CancellationToken.None);
            acknowledged = true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Encerrando: a mensagem volta para a fila quando o canal fecha sem confirmação.
        }
        catch (Exception exception)
        {
            // O aviso continua pendente no banco e é republicado pelo job depois do prazo de republicação.
            logger.LogWarning("NotificationDeliveryError ({ExceptionType})", exception.GetType().Name);
            if (!acknowledged)
            {
                try
                {
                    await channel.BasicNackAsync(args.DeliveryTag, false, false, CancellationToken.None);
                }
                catch
                {
                    // Canal já fechado.
                }
            }
        }
    }
}
