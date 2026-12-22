using FluentValidation;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;

namespace UptimeX.Application.Endpoints.Validation;

internal static class EndpointValidationRules
{
    public static void ValidEndpointName<T>(
        this IRuleBuilder<T, string?> rule) =>
        rule.Custom((value, context) =>
        {
            var name = value?.Trim() ?? string.Empty;
            if (name.Length == 0)
            {
                context.AddFailure("name", "O nome do endpoint é obrigatório.");
            }
            else if (name.Length > Endpoint.MaxNameLength)
            {
                context.AddFailure("name", "O nome do endpoint deve ter no máximo 100 caracteres.");
            }
        });

    public static void ValidEndpointUrl<T>(
        this IRuleBuilder<T, string?> rule) =>
        rule.Custom((value, context) =>
        {
            var url = value ?? string.Empty;
            if (url.Length == 0)
            {
                context.AddFailure("url", "A URL é obrigatória.");
                return;
            }

            if (url.Length > Endpoint.MaxUrlLength)
            {
                context.AddFailure("url", "A URL deve ter no máximo 2048 caracteres.");
                return;
            }

            if (url.Any(char.IsWhiteSpace)
                || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || string.IsNullOrWhiteSpace(uri.Host))
            {
                context.AddFailure("url", "A URL deve ser um endereço HTTP ou HTTPS absoluto válido.");
            }
        });

    public static void ValidEndpointMethod<T>(
        this IRuleBuilder<T, string?> rule) =>
        rule.Custom((value, context) =>
        {
            if (string.IsNullOrWhiteSpace(value)
                || !Enum.GetNames<EndpointHttpMethod>().Contains(value, StringComparer.Ordinal))
            {
                context.AddFailure("method", "O método HTTP informado é inválido.");
            }
        });

    public static void ValidIntervalSeconds<T>(
        this IRuleBuilder<T, int?> rule,
        bool required) =>
        rule.Custom((value, context) =>
        {
            if (!value.HasValue)
            {
                if (required)
                {
                    context.AddFailure("intervalSeconds", "O intervalo de monitoramento é obrigatório.");
                }

                return;
            }

            if (value.Value < Endpoint.MinIntervalSeconds)
            {
                context.AddFailure("intervalSeconds", "O intervalo deve ser de no mínimo 30 segundos.");
            }
            else if (value.Value > Endpoint.MaxIntervalSeconds)
            {
                context.AddFailure("intervalSeconds", "O intervalo deve ser de no máximo 86400 segundos.");
            }
        });

    public static void ValidTimeoutSeconds<T>(
        this IRuleBuilder<T, int?> rule,
        bool required) =>
        rule.Custom((value, context) =>
        {
            if (!value.HasValue)
            {
                if (required)
                {
                    context.AddFailure("timeoutSeconds", "O timeout é obrigatório.");
                }

                return;
            }

            if (value.Value < Endpoint.MinTimeoutSeconds)
            {
                context.AddFailure("timeoutSeconds", "O timeout deve ser de no mínimo 1 segundo.");
            }
            else if (value.Value > Endpoint.MaxTimeoutSeconds)
            {
                context.AddFailure("timeoutSeconds", "O timeout deve ser de no máximo 120 segundos.");
            }
        });

    public static void ValidExpectedStatusCodes<T>(
        this IRuleBuilder<T, IReadOnlyList<int>?> rule,
        bool required) =>
        rule.Custom((value, context) =>
        {
            if (value is null)
            {
                if (required)
                {
                    context.AddFailure("expectedStatusCodes", "Informe ao menos um código HTTP esperado.");
                }

                return;
            }

            if (value.Count == 0)
            {
                context.AddFailure("expectedStatusCodes", "Informe ao menos um código HTTP esperado.");
                return;
            }

            if (value.Count > Endpoint.MaxExpectedStatusCodes)
            {
                context.AddFailure("expectedStatusCodes", "Informe no máximo 500 códigos HTTP esperados.");
                return;
            }

            if (value.Any(code => code < Endpoint.MinStatusCode || code > Endpoint.MaxStatusCode))
            {
                context.AddFailure("expectedStatusCodes", "Os códigos HTTP esperados devem estar entre 100 e 599.");
            }

            if (value.Distinct().Count() != value.Count)
            {
                context.AddFailure("expectedStatusCodes", "Os códigos HTTP esperados não podem se repetir.");
            }
        });

    public static void ValidGroupId<T>(
        this IRuleBuilder<T, Guid?> rule) =>
        rule.Custom((value, context) =>
        {
            if (value == Guid.Empty)
            {
                context.AddFailure("groupId", "O grupo informado é inválido.");
            }
        });
}
