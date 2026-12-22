using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Notifications;

public sealed record PasswordResetMessage(string WhatsAppNumber, string ResetLink);

/// <summary>Fila em processo: enfileira e retorna imediatamente, sem canal de timing para o chamador.</summary>
public sealed class PasswordResetQueue
{
    private readonly Channel<PasswordResetMessage> _channel =
        Channel.CreateBounded<PasswordResetMessage>(new BoundedChannelOptions(1000)
        {
            FullMode = BoundedChannelFullMode.DropWrite
        });

    public bool TryEnqueue(PasswordResetMessage message) => _channel.Writer.TryWrite(message);

    public IAsyncEnumerable<PasswordResetMessage> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}

public sealed class PasswordResetNotifier(
    PasswordResetQueue queue,
    ILogger<PasswordResetNotifier> logger) : IPasswordResetNotifier
{
    public void Enqueue(string whatsAppNumber, string resetLink)
    {
        if (!queue.TryEnqueue(new PasswordResetMessage(whatsAppNumber, resetLink)))
        {
            logger.LogWarning("Fila de mensagens de recuperação de senha cheia; mensagem descartada.");
        }
    }
}

public sealed class PasswordResetDeliveryService(
    PasswordResetQueue queue,
    EvolutionApiClient client,
    IOptions<EvolutionOptions> options,
    ILogger<PasswordResetDeliveryService> logger) : BackgroundService
{
    private const int MaxAttempts = 3;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.ReadAllAsync(stoppingToken))
        {
            await DeliverAsync(message, stoppingToken);
        }
    }

    internal async Task DeliverAsync(PasswordResetMessage message, CancellationToken cancellationToken)
    {
        var text =
            "UptimeX: recebemos um pedido para redefinir sua senha. Use o link abaixo (válido por " +
            $"tempo limitado e de uso único):\n{message.ResetLink}\n" +
            "Se você não fez esse pedido, ignore esta mensagem.";

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await client.SendTextAsync(message.WhatsAppNumber, text, cancellationToken);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // Nunca registrar número, texto, link ou chave: apenas o tipo da falha e a tentativa.
                logger.LogWarning(
                    "Falha ao entregar mensagem de recuperação de senha (tentativa {Attempt} de {Max}): {FailureType}.",
                    attempt,
                    MaxAttempts,
                    exception.GetType().Name);

                if (attempt < MaxAttempts)
                {
                    var delay = options.Value.RetryBaseDelayMilliseconds * (1 << (attempt - 1));
                    await Task.Delay(delay, cancellationToken);
                }
            }
        }

        logger.LogError("Mensagem de recuperação de senha não entregue após {Max} tentativas.", MaxAttempts);
    }
}
