using FluentValidation;

namespace UptimeX.Application.Auth.Commands.ResetPassword;

public sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordValidator()
    {
        RuleFor(command => command.Token).Custom((value, context) =>
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                context.AddFailure("token", "O link de redefinição é inválido ou expirou. Solicite um novo.");
            }
        });

        RuleFor(command => command.NewPassword).Custom((value, context) =>
        {
            PasswordPolicy.Validate(value, "newPassword", context);
        });
    }
}
