using FluentValidation;

namespace UptimeX.Application.Endpoints.Commands.SetEndpointStatus;

public sealed record SetEndpointStatusCommand(Guid Id, bool? IsActive);

public sealed class SetEndpointStatusValidator : AbstractValidator<SetEndpointStatusCommand>
{
    public SetEndpointStatusValidator()
    {
        RuleFor(command => command.IsActive)
            .NotNull()
            .WithMessage("Informe se o monitoramento deve estar ativo ou inativo.");
    }
}
