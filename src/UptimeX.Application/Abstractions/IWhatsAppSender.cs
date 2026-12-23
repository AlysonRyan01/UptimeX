namespace UptimeX.Application.Abstractions;

public enum WhatsAppSendResult
{
    Sent,
    Transient,
    Rejected
}

/// <summary>Envio de texto por WhatsApp. Nunca lança por falha do provedor; devolve o resultado tipado.</summary>
public interface IWhatsAppSender
{
    /// <summary>Falso quando o provedor não está configurado (ambiente de desenvolvimento).</summary>
    bool IsEnabled { get; }

    Task<WhatsAppSendResult> SendAsync(string number, string text, CancellationToken cancellationToken = default);
}
