using FluentValidation;
using UptimeX.Domain.Entities;

namespace UptimeX.Application.Auth.Commands.ForgotPassword;

public sealed class ForgotPasswordValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordValidator()
    {
        RuleFor(command => command.Email).Custom((value, context) =>
        {
            if (!User.IsValidEmail(value))
            {
                context.AddFailure("email", "Informe um e-mail válido.");
            }
        });
    }
}
