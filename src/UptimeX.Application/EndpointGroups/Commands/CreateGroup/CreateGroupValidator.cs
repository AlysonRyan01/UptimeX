using FluentValidation;
using UptimeX.Domain.Entities;

namespace UptimeX.Application.EndpointGroups.Commands.CreateGroup;

public sealed class CreateGroupValidator : AbstractValidator<CreateGroupCommand>
{
    public CreateGroupValidator()
    {
        RuleFor(command => command.Name).Custom((value, context) =>
        {
            var name = value?.Trim() ?? string.Empty;
            if (name.Length == 0)
            {
                context.AddFailure("name", "O nome do grupo é obrigatório.");
            }
            else if (name.Length > EndpointGroup.MaxNameLength)
            {
                context.AddFailure("name", "O nome do grupo deve ter no máximo 80 caracteres.");
            }
        });

        RuleFor(command => command.Description).Custom((value, context) =>
        {
            var description = value?.Trim() ?? string.Empty;
            if (description.Length > EndpointGroup.MaxDescriptionLength)
            {
                context.AddFailure("description", "A descrição deve ter no máximo 255 caracteres.");
            }
        });
    }
}
