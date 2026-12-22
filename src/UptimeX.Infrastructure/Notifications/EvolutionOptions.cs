namespace UptimeX.Infrastructure.Notifications;

public sealed class EvolutionOptions
{
    public const string SectionName = "Evolution";

    public bool Enabled { get; set; }

    public string BaseUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string Instance { get; set; } = string.Empty;

    /// <summary>Espera base entre tentativas (dobra a cada tentativa). Configurável para testes.</summary>
    public int RetryBaseDelayMilliseconds { get; set; } = 1000;
}
