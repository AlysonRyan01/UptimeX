namespace UptimeX.Application.Abstractions;

public enum WhatsAppSendResult
{
    Sent,
    Transient,
    Rejected
}

public interface IWhatsAppSender
{
    bool IsEnabled { get; }

    Task<WhatsAppSendResult> SendAsync(string number, string text, CancellationToken cancellationToken = default);
}
