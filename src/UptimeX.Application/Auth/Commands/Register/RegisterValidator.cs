using FluentValidation;
using UptimeX.Domain.Entities;

namespace UptimeX.Application.Auth.Commands.Register;

public sealed class RegisterValidator : AbstractValidator<RegisterCommand>
{
    public const int MinPasswordLength = 10;
    public const int MaxPasswordLength = 128;

    public RegisterValidator()
    {
        RuleFor(command => command.Name).Custom((value, context) =>
        {
            var name = value?.Trim() ?? string.Empty;
            if (name.Length == 0)
            {
                context.AddFailure("name", "O nome é obrigatório.");
            }
            else if (name.Length > User.MaxNameLength)
            {
                context.AddFailure("name", "O nome deve ter no máximo 100 caracteres.");
            }
        });

        RuleFor(command => command.Email).Custom((value, context) =>
        {
            if (!User.IsValidEmail(value))
            {
                context.AddFailure("email", "Informe um e-mail válido, com até 254 caracteres.");
            }
        });

        RuleFor(command => command.WhatsAppNumber).Custom((value, context) =>
        {
            if (!User.IsValidWhatsApp(User.NormalizeWhatsApp(value)))
            {
                context.AddFailure("whatsAppNumber", "Informe o WhatsApp com código do país e de 8 a 15 dígitos.");
            }
        });

        RuleFor(command => command.Password).Custom((value, context) =>
        {
            PasswordPolicy.Validate(value, "password", context);
        });

        RuleFor(command => command.OrganizationName).Custom((value, context) =>
        {
            if (value is not null && value.Trim().Length > Organization.MaxNameLength)
            {
                context.AddFailure("organizationName", "O nome da organização deve ter no máximo 100 caracteres.");
            }
        });
    }
}
