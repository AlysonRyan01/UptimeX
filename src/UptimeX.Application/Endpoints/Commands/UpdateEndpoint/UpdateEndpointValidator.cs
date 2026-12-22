using FluentValidation;
using UptimeX.Application.Endpoints.Validation;

namespace UptimeX.Application.Endpoints.Commands.UpdateEndpoint;

public sealed class UpdateEndpointValidator : AbstractValidator<UpdateEndpointCommand>
{
    public UpdateEndpointValidator()
    {
        RuleFor(command => command.Name).ValidEndpointName();
        RuleFor(command => command.Url).ValidEndpointUrl();
        RuleFor(command => command.Method).ValidEndpointMethod();
        RuleFor(command => command.IntervalSeconds).ValidIntervalSeconds(required: true);
        RuleFor(command => command.TimeoutSeconds).ValidTimeoutSeconds(required: true);
        RuleFor(command => command.ExpectedStatusCodes).ValidExpectedStatusCodes(required: true);
        RuleFor(command => command.GroupId).ValidGroupId();

        RuleFor(command => command).Custom((command, context) =>
        {
            if (command.IntervalSeconds.HasValue
                && command.TimeoutSeconds.HasValue
                && command.TimeoutSeconds.Value > command.IntervalSeconds.Value)
            {
                context.AddFailure(
                    "timeoutSeconds",
                    "O timeout não pode ser maior que o intervalo de monitoramento.");
            }
        });
    }
}
