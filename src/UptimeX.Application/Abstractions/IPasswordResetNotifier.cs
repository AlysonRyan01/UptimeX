namespace UptimeX.Application.Abstractions;

public interface IPasswordResetNotifier
{
    /// <summary>
    /// Enfileira o envio do link de redefinição ao WhatsApp informado e retorna imediatamente.
    /// Falhas de entrega nunca chegam ao chamador.
    /// </summary>
    void Enqueue(string whatsAppNumber, string resetLink);
}
