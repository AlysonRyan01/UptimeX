namespace UptimeX.Application.Monitoring;

/// <summary>Parâmetros de plataforma do monitoramento (seção `Monitoring`); não são campos do endpoint.</summary>
public sealed class MonitoringOptions
{
    public const string SectionName = "Monitoring";

    public bool Enabled { get; set; } = true;

    public int FailureThreshold { get; set; } = 3;

    public int RetentionDays { get; set; } = 30;

    public int MaxConcurrency { get; set; } = 20;

    public int DispatchIntervalSeconds { get; set; } = 5;

    public int LeaseGraceSeconds { get; set; } = 30;

    public int ManualChecksPerMinute { get; set; } = 10;

    public int MaxResponseHeadersKilobytes { get; set; } = 16;

    public bool AllowPrivateDestinations { get; set; }

    public string UserAgent { get; set; } = "UptimeX/1.0 (+monitoring)";

    /// <summary>Falha o startup com mensagem clara quando algum valor está fora da faixa.</summary>
    public void Validate()
    {
        Require(FailureThreshold, 1, 10, nameof(FailureThreshold));
        Require(RetentionDays, 1, 365, nameof(RetentionDays));
        Require(MaxConcurrency, 1, 200, nameof(MaxConcurrency));
        Require(DispatchIntervalSeconds, 1, 60, nameof(DispatchIntervalSeconds));
        Require(LeaseGraceSeconds, 5, 300, nameof(LeaseGraceSeconds));
        Require(ManualChecksPerMinute, 1, 120, nameof(ManualChecksPerMinute));
        Require(MaxResponseHeadersKilobytes, 1, 64, nameof(MaxResponseHeadersKilobytes));
    }

    private static void Require(int value, int min, int max, string name)
    {
        if (value < min || value > max)
        {
            throw new InvalidOperationException(
                $"Monitoring:{name} deve estar entre {min} e {max} (valor atual: {value}).");
        }
    }
}
