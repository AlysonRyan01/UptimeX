using System.Net;
using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Notifications;

public sealed class EvolutionWhatsAppSender(
    EvolutionApiClient client,
    ILogger<EvolutionWhatsAppSender> logger) : IWhatsAppSender
{
    public bool IsEnabled => true;

    public async Task<WhatsAppSendResult> SendAsync(string number, string text, CancellationToken cancellationToken = default)
    {
        try
        {
            await client.SendTextAsync(number, text, cancellationToken);
            return WhatsAppSendResult.Sent;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException exception) when (exception.StatusCode is { } status)
        {
            logger.LogWarning("WhatsAppSendFailed status {Status}", (int)status);
            return IsTransient(status) ? WhatsAppSendResult.Transient : WhatsAppSendResult.Rejected;
        }
        catch (Exception exception)
        {
            logger.LogWarning("WhatsAppSendFailed ({ExceptionType})", exception.GetType().Name);
            return WhatsAppSendResult.Transient;
        }
    }

    private static bool IsTransient(HttpStatusCode status) =>
        status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)status >= 500;
}

public sealed class DisabledWhatsAppSender : IWhatsAppSender
{
    public bool IsEnabled => false;

    public Task<WhatsAppSendResult> SendAsync(string number, string text, CancellationToken cancellationToken = default) =>
        Task.FromResult(WhatsAppSendResult.Rejected);
}
