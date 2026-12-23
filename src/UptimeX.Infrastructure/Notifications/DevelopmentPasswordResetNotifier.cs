using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Notifications;

public sealed class DevelopmentPasswordResetNotifier : IPasswordResetNotifier
{
    public void Enqueue(string whatsAppNumber, string resetLink) =>
        Console.Out.WriteLine($"[DEV] Link de redefinição de senha para o WhatsApp {whatsAppNumber}: {resetLink}");
}
