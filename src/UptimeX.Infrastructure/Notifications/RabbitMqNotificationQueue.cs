using System.Text;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Notifications;

internal static class RabbitMqConnection
{
    public static ConnectionFactory CreateFactory(RabbitMqOptions options) =>
        new()
        {
            HostName = options.Host,
            Port = options.Port,
            UserName = options.User,
            Password = options.Password,
            AutomaticRecoveryEnabled = true,
            ConsumerDispatchConcurrency = 4
        };

    public static Task DeclareQueueAsync(IChannel channel, string queue, CancellationToken cancellationToken) =>
        channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
}

/// <summary>
/// Publica o id do aviso numa fila durável, com confirmação do broker. A conexão é criada sob demanda e
/// descartada em caso de erro, para que a próxima publicação reconecte.
/// </summary>
public sealed class RabbitMqNotificationQueue(IOptions<RabbitMqOptions> options) : INotificationQueue, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(Guid notificationId, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_channel is not { IsOpen: true })
            {
                await ResetAsync();
                _connection = await RabbitMqConnection.CreateFactory(settings).CreateConnectionAsync(cancellationToken);
                _channel = await _connection.CreateChannelAsync(
                    new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                    cancellationToken);
                await RabbitMqConnection.DeclareQueueAsync(_channel, settings.Queue, cancellationToken);
            }

            await _channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: settings.Queue,
                mandatory: false,
                basicProperties: new BasicProperties { Persistent = true },
                body: Encoding.UTF8.GetBytes(notificationId.ToString()),
                cancellationToken: cancellationToken);
        }
        catch
        {
            await ResetAsync();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ResetAsync();
        _gate.Dispose();
    }

    private async Task ResetAsync()
    {
        try
        {
            if (_channel is not null)
            {
                await _channel.DisposeAsync();
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
            }
        }
        catch
        {
            // Já estava quebrada: nada a limpar.
        }
        finally
        {
            _channel = null;
            _connection = null;
        }
    }
}
