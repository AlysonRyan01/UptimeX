using FluentValidation;
using UptimeX.Application.Endpoints.Validation;
using UptimeX.Domain.Entities;

namespace UptimeX.Application.Endpoints.Commands.CreateEndpoint;

public sealed class CreateEndpointValidator : AbstractValidator<CreateEndpointCommand>
{
    public CreateEndpointValidator()
    {
        RuleFor(command => command.Name).ValidEndpointName();
        RuleFor(command => command.Url).ValidEndpointUrl();
        RuleFor(command => command.Method).ValidEndpointMethod();
        RuleFor(command => command.IntervalSeconds).ValidIntervalSeconds(required: false);
        RuleFor(command => command.TimeoutSeconds).ValidTimeoutSeconds(required: false);
        RuleFor(command => command.ExpectedStatusCodes).ValidExpectedStatusCodes(required: false);
        RuleFor(command => command.GroupId).ValidGroupId();

        RuleFor(command => command).Custom((command, context) =>
        {
            var interval = command.IntervalSeconds ?? Endpoint.DefaultIntervalSeconds;
            var timeout = command.TimeoutSeconds ?? Endpoint.DefaultTimeoutSeconds;
            if (timeout > interval)
            {
                context.AddFailure(
                    "timeoutSeconds",
                    "O timeout não pode ser maior que o intervalo de monitoramento.");
            }
        });
    }
}
