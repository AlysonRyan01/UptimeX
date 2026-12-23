namespace UptimeX.Application.Abstractions;

public interface IPasswordResetNotifier
{
    void Enqueue(string whatsAppNumber, string resetLink);
}
