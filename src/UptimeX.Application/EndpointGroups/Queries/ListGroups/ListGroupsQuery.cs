using FluentValidation;

namespace UptimeX.Application.EndpointGroups.Queries.ListGroups;

public sealed record ListGroupsQuery(int? Page, int? PageSize);

public sealed class ListGroupsQueryValidator : AbstractValidator<ListGroupsQuery>
{
    public ListGroupsQueryValidator()
    {
        RuleFor(query => query).Custom((query, context) =>
        {
            if (query.Page is <= 0)
            {
                context.AddFailure("page", "A página deve ser maior ou igual a 1.");
            }

            if (query.PageSize is < 1 or > 100)
            {
                context.AddFailure("pageSize", "O tamanho da página deve estar entre 1 e 100.");
            }
        });
    }
}
