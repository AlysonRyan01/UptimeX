using System.Text.Json;
using FluentValidation.Results;
using UptimeX.Domain.Common;

namespace UptimeX.Application.Common;

public static class ValidationResultExtensions
{
    public static bool TryGetError(this ValidationResult result, out Error error)
    {
        if (result.IsValid)
        {
            error = Error.None;
            return false;
        }

        var errors = result.Errors
            .GroupBy(failure => ToFieldName(failure.PropertyName))
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray());

        error = Error.Validation("Dados inválidos.", errors);
        return true;
    }

    private static string ToFieldName(string propertyName)
    {
        if (string.IsNullOrEmpty(propertyName))
        {
            return string.Empty;
        }

        var bracketIndex = propertyName.IndexOf('[', StringComparison.Ordinal);
        if (bracketIndex > 0)
        {
            propertyName = propertyName[..bracketIndex];
        }

        return JsonNamingPolicy.CamelCase.ConvertName(propertyName);
    }
}
