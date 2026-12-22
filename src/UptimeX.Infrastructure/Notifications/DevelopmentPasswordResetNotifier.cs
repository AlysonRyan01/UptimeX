using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Notifications;

/// <summary>
/// Exclusivo de Development: escreve a mensagem direto no console (não no Serilog), para que o
/// link de redefinição nunca entre em logs estruturados.
/// </summary>
public sealed class DevelopmentPasswordResetNotifier : IPasswordResetNotifier
{
    public void Enqueue(string whatsAppNumber, string resetLink) =>
        Console.Out.WriteLine($"[DEV] Link de redefinição de senha para o WhatsApp {whatsAppNumber}: {resetLink}");
}
