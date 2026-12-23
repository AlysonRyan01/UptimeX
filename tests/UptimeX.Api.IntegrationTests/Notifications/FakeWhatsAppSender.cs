using System.Collections.Concurrent;
using UptimeX.Application.Abstractions;

namespace UptimeX.Api.IntegrationTests.Notifications;

/// <summary>Remetente de WhatsApp falso e seguro para uso concorrente; registra o que foi enviado.</summary>
public sealed class FakeWhatsAppSender : IWhatsAppSender
{
    private readonly ConcurrentQueue<(string Number, string Text)> _sent = new();
    private readonly ConcurrentQueue<WhatsAppSendResult> _script = new();
    private int _calls;

    public bool IsEnabled { get; set; } = true;

    public WhatsAppSendResult Default { get; set; } = WhatsAppSendResult.Sent;

    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    public int Calls => Volatile.Read(ref _calls);

    public IReadOnlyList<(string Number, string Text)> Sent => _sent.ToArray();

    public void Enqueue(params WhatsAppSendResult[] results)
    {
        foreach (var result in results)
        {
            _script.Enqueue(result);
        }
    }

    public async Task<WhatsAppSendResult> SendAsync(string number, string text, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _calls);
        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, cancellationToken);
        }

        var result = _script.TryDequeue(out var scripted) ? scripted : Default;
        if (result == WhatsAppSendResult.Sent)
        {
            _sent.Enqueue((number, text));
        }

        return result;
    }
}
