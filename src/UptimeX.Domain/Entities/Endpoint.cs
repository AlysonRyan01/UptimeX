using UptimeX.Domain.Common;
using UptimeX.Domain.Enums;

namespace UptimeX.Domain.Entities;

public sealed class Endpoint
{
    public const int DefaultIntervalSeconds = 300;
    public const int DefaultTimeoutSeconds = 30;
    public const int MinIntervalSeconds = 30;
    public const int MaxIntervalSeconds = 86400;
    public const int MinTimeoutSeconds = 1;
    public const int MaxTimeoutSeconds = 120;
    public const int MaxNameLength = 100;
    public const int MaxUrlLength = 2048;
    public const int MaxExpectedStatusCodes = 500;
    public const int MinStatusCode = 100;
    public const int MaxStatusCode = 599;

    private Endpoint()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid? GroupId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Url { get; private set; } = string.Empty;

    public EndpointHttpMethod HttpMethod { get; private set; }

    public int IntervalSeconds { get; private set; }

    public int TimeoutSeconds { get; private set; }

    public int[] ExpectedStatusCodes { get; private set; } = [];

    public bool IsActive { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public EndpointGroup? Group { get; private set; }

    public static Result<Endpoint> Create(
        Guid tenantId,
        string? name,
        string? url,
        EndpointHttpMethod? method,
        int? intervalSeconds,
        int? timeoutSeconds,
        IReadOnlyCollection<int>? expectedStatusCodes,
        bool? isActive,
        Guid? groupId,
        DateTimeOffset now)
    {
        var errors = ValidateFields(
            name,
            url,
            method,
            intervalSeconds,
            timeoutSeconds,
            expectedStatusCodes,
            groupId,
            applyDefaults: true,
            out var normalizedName,
            out var normalizedUrl,
            out var normalizedCodes,
            out var effectiveInterval,
            out var effectiveTimeout);

        if (tenantId == Guid.Empty)
        {
            AddError(errors, "tenantId", "O tenant é obrigatório.");
        }

        if (errors.Count > 0)
        {
            return Result.Failure<Endpoint>(BuildValidationError(errors));
        }

        var endpoint = new Endpoint
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            GroupId = groupId,
            Name = normalizedName,
            Url = normalizedUrl,
            HttpMethod = method!.Value,
            IntervalSeconds = effectiveInterval,
            TimeoutSeconds = effectiveTimeout,
            ExpectedStatusCodes = normalizedCodes,
            IsActive = isActive ?? true,
            IsDeleted = false,
            DeletedAtUtc = null,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        return Result.Success(endpoint);
    }

    public Result Update(
        string? name,
        string? url,
        EndpointHttpMethod? method,
        int? intervalSeconds,
        int? timeoutSeconds,
        IReadOnlyCollection<int>? expectedStatusCodes,
        Guid? groupId,
        DateTimeOffset now)
    {
        if (IsDeleted)
        {
            return Result.Failure(Error.Validation("id", "Endpoints excluídos não podem ser alterados."));
        }

        var errors = ValidateFields(
            name,
            url,
            method,
            intervalSeconds,
            timeoutSeconds,
            expectedStatusCodes,
            groupId,
            applyDefaults: false,
            out var normalizedName,
            out var normalizedUrl,
            out var normalizedCodes,
            out var effectiveInterval,
            out var effectiveTimeout);

        if (errors.Count > 0)
        {
            return Result.Failure(BuildValidationError(errors));
        }

        GroupId = groupId;
        Name = normalizedName;
        Url = normalizedUrl;
        HttpMethod = method!.Value;
        IntervalSeconds = effectiveInterval;
        TimeoutSeconds = effectiveTimeout;
        ExpectedStatusCodes = normalizedCodes;
        UpdatedAtUtc = now;

        return Result.Success();
    }

    /// <summary>Sucesso somente quando o código recebido está entre os esperados.</summary>
    public bool Evaluate(int statusCode) => ExpectedStatusCodes.Contains(statusCode);

    public Result SetActive(bool isActive, DateTimeOffset now)
    {
        if (IsDeleted)
        {
            return Result.Failure(Error.Validation("id", "Endpoints excluídos não podem ser alterados."));
        }

        IsActive = isActive;
        UpdatedAtUtc = now;

        return Result.Success();
    }

    public Result SoftDelete(DateTimeOffset now)
    {
        if (IsDeleted)
        {
            return Result.Failure(Error.Validation("id", "O endpoint já foi excluído."));
        }

        IsDeleted = true;
        DeletedAtUtc = now;
        UpdatedAtUtc = now;

        return Result.Success();
    }

    public Result ClearGroup(DateTimeOffset now)
    {
        if (IsDeleted)
        {
            return Result.Failure(Error.Validation("id", "Endpoints excluídos não podem ser alterados."));
        }

        if (GroupId is null)
        {
            return Result.Success();
        }

        GroupId = null;
        UpdatedAtUtc = now;

        return Result.Success();
    }

    private static Dictionary<string, List<string>> ValidateFields(
        string? name,
        string? url,
        EndpointHttpMethod? method,
        int? intervalSeconds,
        int? timeoutSeconds,
        IReadOnlyCollection<int>? expectedStatusCodes,
        Guid? groupId,
        bool applyDefaults,
        out string normalizedName,
        out string normalizedUrl,
        out int[] normalizedCodes,
        out int effectiveInterval,
        out int effectiveTimeout)
    {
        var errors = new Dictionary<string, List<string>>();

        normalizedName = name?.Trim() ?? string.Empty;
        if (normalizedName.Length == 0)
        {
            AddError(errors, "name", "O nome do endpoint é obrigatório.");
        }
        else if (normalizedName.Length > MaxNameLength)
        {
            AddError(errors, "name", "O nome do endpoint deve ter no máximo 100 caracteres.");
        }

        normalizedUrl = url ?? string.Empty;
        if (normalizedUrl.Length == 0)
        {
            AddError(errors, "url", "A URL é obrigatória.");
        }
        else if (normalizedUrl.Length > MaxUrlLength)
        {
            AddError(errors, "url", "A URL deve ter no máximo 2048 caracteres.");
        }
        else if (!IsValidHttpUrl(normalizedUrl))
        {
            AddError(errors, "url", "A URL deve ser um endereço HTTP ou HTTPS absoluto válido.");
        }

        if (!method.HasValue || !Enum.IsDefined(method.Value))
        {
            AddError(errors, "method", "O método HTTP informado é inválido.");
        }

        var interval = intervalSeconds ?? (applyDefaults ? DefaultIntervalSeconds : null);
        effectiveInterval = interval ?? 0;
        if (!interval.HasValue)
        {
            AddError(errors, "intervalSeconds", "O intervalo de monitoramento é obrigatório.");
        }
        else if (interval.Value < MinIntervalSeconds)
        {
            AddError(errors, "intervalSeconds", "O intervalo deve ser de no mínimo 30 segundos.");
        }
        else if (interval.Value > MaxIntervalSeconds)
        {
            AddError(errors, "intervalSeconds", "O intervalo deve ser de no máximo 86400 segundos.");
        }

        var timeout = timeoutSeconds ?? (applyDefaults ? DefaultTimeoutSeconds : null);
        effectiveTimeout = timeout ?? 0;
        if (!timeout.HasValue)
        {
            AddError(errors, "timeoutSeconds", "O timeout é obrigatório.");
        }
        else if (timeout.Value < MinTimeoutSeconds)
        {
            AddError(errors, "timeoutSeconds", "O timeout deve ser de no mínimo 1 segundo.");
        }
        else if (timeout.Value > MaxTimeoutSeconds)
        {
            AddError(errors, "timeoutSeconds", "O timeout deve ser de no máximo 120 segundos.");
        }

        if (interval.HasValue && timeout.HasValue && timeout.Value > interval.Value)
        {
            AddError(errors, "timeoutSeconds", "O timeout não pode ser maior que o intervalo de monitoramento.");
        }

        var codes = expectedStatusCodes ?? (applyDefaults ? [200] : null);
        normalizedCodes = [];
        if (codes is null || codes.Count == 0)
        {
            AddError(errors, "expectedStatusCodes", "Informe ao menos um código HTTP esperado.");
        }
        else if (codes.Count > MaxExpectedStatusCodes)
        {
            AddError(errors, "expectedStatusCodes", "Informe no máximo 500 códigos HTTP esperados.");
        }
        else if (codes.Any(code => code < MinStatusCode || code > MaxStatusCode))
        {
            AddError(errors, "expectedStatusCodes", "Os códigos HTTP esperados devem estar entre 100 e 599.");
        }
        else if (codes.Distinct().Count() != codes.Count)
        {
            AddError(errors, "expectedStatusCodes", "Os códigos HTTP esperados não podem se repetir.");
        }
        else
        {
            normalizedCodes = codes.OrderBy(code => code).ToArray();
        }

        if (groupId == Guid.Empty)
        {
            AddError(errors, "groupId", "O grupo informado é inválido.");
        }

        return errors;
    }

    private static bool IsValidHttpUrl(string url)
    {
        if (url.Any(char.IsWhiteSpace))
        {
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrWhiteSpace(uri.Host);
    }

    private static Error BuildValidationError(Dictionary<string, List<string>> errors) =>
        Error.Validation(
            "Dados inválidos.",
            errors.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()));

    private static void AddError(Dictionary<string, List<string>> errors, string field, string message)
    {
        if (!errors.TryGetValue(field, out var messages))
        {
            messages = [];
            errors[field] = messages;
        }

        messages.Add(message);
    }
}
