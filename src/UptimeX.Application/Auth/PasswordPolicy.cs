using FluentValidation;
using UptimeX.Application.Auth.Commands.Register;

namespace UptimeX.Application.Auth;

internal static class PasswordPolicy
{
    public static void Validate<T>(string? password, string field, ValidationContext<T> context)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(password))
        {
            context.AddFailure(field, "A senha é obrigatória e não pode conter apenas espaços.");
        }
        else if (password.Length < RegisterValidator.MinPasswordLength)
        {
            context.AddFailure(field, "A senha deve ter no mínimo 10 caracteres.");
        }
        else if (password.Length > RegisterValidator.MaxPasswordLength)
        {
            context.AddFailure(field, "A senha deve ter no máximo 128 caracteres.");
        }
    }
}
