using FluentValidation;

namespace UptimeX.Application.Endpoints.Queries.ListEndpoints;

public sealed record ListEndpointsQuery(
    int? Page,
    int? PageSize,
    string? Search,
    Guid? GroupId,
    bool? Ungrouped,
    bool? IsActive,
    string? State = null);

public sealed class ListEndpointsQueryValidator : AbstractValidator<ListEndpointsQuery>
{
    public static bool TryParseState(string? value, out UptimeX.Domain.Enums.EndpointHealthState state) =>
        Enum.TryParse(value, ignoreCase: true, out state) && Enum.IsDefined(state);

    public ListEndpointsQueryValidator()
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

            if (query.Search is { Length: > 200 })
            {
                context.AddFailure("search", "A busca deve ter no máximo 200 caracteres.");
            }

            if (query.State is not null && !ListEndpointsQueryValidator.TryParseState(query.State, out _))
            {
                context.AddFailure("state", "O estado deve ser Waiting, Online, Offline ou Paused.");
            }

            if (query.GroupId.HasValue && query.Ungrouped == true)
            {
                context.AddFailure(
                    "groupId",
                    "Os filtros groupId e ungrouped não podem ser usados juntos.");
            }
        });
    }
}
