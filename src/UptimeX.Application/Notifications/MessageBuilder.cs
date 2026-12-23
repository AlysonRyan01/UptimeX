using System.Globalization;
using System.Text;

namespace UptimeX.Application.Notifications;

/// <summary>
/// Monta o texto simples dos avisos. Nunca inclui a URL do endpoint, credenciais ou o texto da descrição
/// do incidente.
/// </summary>
public static class MessageBuilder
{
    public const int MaxNameLength = 80;
    public const int MaxMessageLength = 600;

    // O Brasil não tem horário de verão desde 2019; um deslocamento fixo evita depender do banco de fusos.
    private static readonly TimeSpan BrasiliaOffset = TimeSpan.FromHours(-3);

    public static string BuildOpening(string endpointName, DateTimeOffset startedAtUtc, string? failureMessage)
    {
        var builder = new StringBuilder();
        builder.Append("Endpoint fora do ar: ").Append(Clean(endpointName, MaxNameLength)).Append('\n');
        builder.Append("Início: ").Append(FormatTime(startedAtUtc)).Append('\n');
        if (!string.IsNullOrWhiteSpace(failureMessage))
        {
            builder.Append("Motivo: ").Append(Clean(failureMessage, 200)).Append('\n');
        }

        return Finish(builder);
    }

    public static string BuildResolution(
        string endpointName,
        DateTimeOffset startedAtUtc,
        DateTimeOffset endedAtUtc,
        string? resolvedByName,
        bool hasDescription)
    {
        var builder = new StringBuilder();
        builder.Append("Endpoint de volta: ").Append(Clean(endpointName, MaxNameLength)).Append('\n');
        builder.Append("Duração da indisponibilidade: ").Append(FormatDuration(endedAtUtc - startedAtUtc)).Append('\n');
        if (resolvedByName is not null)
        {
            builder.Append("Resolvido manualmente por ").Append(Clean(resolvedByName, MaxNameLength)).Append('\n');
            if (hasDescription)
            {
                builder.Append("O incidente tem uma descrição registrada.").Append('\n');
            }
        }

        return Finish(builder);
    }

    public static string FormatDuration(TimeSpan duration)
    {
        var total = (long)Math.Max(duration.TotalSeconds, 0);
        if (total < 60)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{total} s");
        }

        var minutes = total / 60;
        if (minutes < 60)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{minutes} min");
        }

        var hours = minutes / 60;
        var rest = minutes % 60;
        return rest == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours} h")
            : string.Create(CultureInfo.InvariantCulture, $"{hours} h {rest} min");
    }

    private static string FormatTime(DateTimeOffset utc) =>
        utc.ToOffset(BrasiliaOffset).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + " (Brasília)";

    /// <summary>Troca quebras de linha e tabulações por espaço e limita o tamanho do trecho variável.</summary>
    private static string Clean(string value, int maxLength)
    {
        var chars = value.Select(character => char.IsControl(character) ? ' ' : character).ToArray();
        var cleaned = string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return cleaned.Length > maxLength ? cleaned[..maxLength] : cleaned;
    }

    private static string Finish(StringBuilder builder)
    {
        var text = builder.ToString().TrimEnd();
        return text.Length > MaxMessageLength ? text[..MaxMessageLength] : text;
    }
}
