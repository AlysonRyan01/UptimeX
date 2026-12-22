using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Entities;

/// <summary>Registro imutável de uma execução de verificação. Nunca guarda corpo, cabeçalhos, IP ou URL.</summary>
public sealed class CheckResult
{
    public const int MaxFailureMessageLength = 200;

    private CheckResult()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid EndpointId { get; private set; }

    public CheckOrigin Origin { get; private set; }

    public DateTimeOffset StartedAtUtc { get; private set; }

    public int DurationMs { get; private set; }

    public bool IsSuccess { get; private set; }

    public int? StatusCode { get; private set; }

    public int? ResponseTimeMs { get; private set; }

    public CheckFailureCategory? FailureCategory { get; private set; }

    public string? FailureMessage { get; private set; }

    public static CheckResult Success(
        Guid tenantId,
        Guid endpointId,
        CheckOrigin origin,
        DateTimeOffset startedAtUtc,
        int durationMs,
        int statusCode,
        int responseTimeMs) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            EndpointId = endpointId,
            Origin = origin,
            StartedAtUtc = startedAtUtc,
            DurationMs = Math.Max(0, durationMs),
            IsSuccess = true,
            StatusCode = statusCode,
            ResponseTimeMs = Math.Max(0, responseTimeMs)
        };

    public static CheckResult Failure(
        Guid tenantId,
        Guid endpointId,
        CheckOrigin origin,
        DateTimeOffset startedAtUtc,
        int durationMs,
        CheckFailureCategory category,
        int? statusCode = null,
        int? responseTimeMs = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            EndpointId = endpointId,
            Origin = origin,
            StartedAtUtc = startedAtUtc,
            DurationMs = Math.Max(0, durationMs),
            IsSuccess = false,
            StatusCode = statusCode,
            ResponseTimeMs = responseTimeMs is null ? null : Math.Max(0, responseTimeMs.Value),
            FailureCategory = category,
            FailureMessage = MessageFor(category, statusCode)
        };

    public static string MessageFor(CheckFailureCategory category, int? statusCode = null) =>
        category switch
        {
            CheckFailureCategory.UnexpectedStatusCode => statusCode is null
                ? "O destino respondeu com um código de status inesperado."
                : $"O destino respondeu com o código {statusCode}, que não está entre os esperados.",
            CheckFailureCategory.Timeout => "O destino não respondeu dentro do tempo limite.",
            CheckFailureCategory.ConnectionFailed => "Não foi possível conectar ao destino.",
            CheckFailureCategory.DnsFailure => "Não foi possível resolver o endereço do destino.",
            CheckFailureCategory.TlsFailure => "Falha na conexão segura (TLS) com o destino.",
            CheckFailureCategory.BlockedDestination => "destino não permitido",
            _ => "Erro interno ao executar a verificação."
        };
}
