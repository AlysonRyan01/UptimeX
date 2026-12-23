namespace UptimeX.Application.Abstractions;

/// <summary>Avisa os painéis abertos de uma organização de que os dados mudaram.</summary>
public interface IDashboardNotifier
{
    /// <summary>Não bloqueia nem lança: uma falha no tempo real nunca afeta quem gravou os dados.</summary>
    void Changed(Guid tenantId);
}
