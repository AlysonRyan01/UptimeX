using FluentValidation;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Incidents.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Incidents.Queries.ListIncidents;

public sealed record ListIncidentsQuery(
    Guid? EndpointId,
    string? Status,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int? Page,
    int? PageSize);

public sealed class ListIncidentsQueryValidator : AbstractValidator<ListIncidentsQuery>
{
    public const int MaxPeriodDays = 366;
    public const int MaxPageSize = 100;

    public ListIncidentsQueryValidator()
    {
        RuleFor(query => query).Custom((query, context) =>
        {
            if (query.Page is <= 0)
            {
                context.AddFailure("page", "A página deve ser maior ou igual a 1.");
            }

            if (query.PageSize is < 1 or > MaxPageSize)
            {
                context.AddFailure("pageSize", $"O tamanho da página deve estar entre 1 e {MaxPageSize}.");
            }

            if (query.Status is not null && !IsOpenFilter(query.Status) && !IsClosedFilter(query.Status))
            {
                context.AddFailure("status", "A situação deve ser 'open' ou 'closed'.");
            }

            if (query.From.HasValue && query.To.HasValue)
            {
                if (query.From > query.To)
                {
                    context.AddFailure("from", "A data inicial não pode ser posterior à data final.");
                }
                else if (query.To.Value - query.From.Value > TimeSpan.FromDays(MaxPeriodDays))
                {
                    context.AddFailure("from", $"O período não pode ser maior que {MaxPeriodDays} dias.");
                }
            }
        });
    }

    public static bool IsOpenFilter(string? status) =>
        string.Equals(status, "open", StringComparison.OrdinalIgnoreCase);

    public static bool IsClosedFilter(string? status) =>
        string.Equals(status, "closed", StringComparison.OrdinalIgnoreCase);
}

public sealed class ListIncidentsHandler(
    ListIncidentsQueryValidator validator,
    IEndpointRepository endpointRepository,
    IIncidentRepository incidentRepository,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    /// <summary>Lista da organização; `EndpointId` é apenas um filtro (endpoint desconhecido = lista vazia).</summary>
    public Task<Result<IncidentPageDto>> HandleAsync(
        ListIncidentsQuery query,
        CancellationToken cancellationToken = default) =>
        ListAsync(query, endpointFromRoute: false, cancellationToken);

    /// <summary>Lista de um endpoint (rota `/endpoints/{id}/incidents`): endpoint inexistente ou de outro tenant → 404.</summary>
    public Task<Result<IncidentPageDto>> HandleForEndpointAsync(
        ListIncidentsQuery query,
        CancellationToken cancellationToken = default) =>
        ListAsync(query, endpointFromRoute: true, cancellationToken);

    private async Task<Result<IncidentPageDto>> ListAsync(
        ListIncidentsQuery query,
        bool endpointFromRoute,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(query, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<IncidentPageDto>(validationError);
        }

        if (endpointFromRoute)
        {
            var endpoint = query.EndpointId is { } id
                ? await endpointRepository.GetByIdAsync(currentUser.TenantId, id, cancellationToken)
                : null;
            if (endpoint is null)
            {
                return Result.Failure<IncidentPageDto>(Error.NotFound());
            }
        }

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? 20;
        bool? isOpen = ListIncidentsQueryValidator.IsOpenFilter(query.Status)
            ? true
            : ListIncidentsQueryValidator.IsClosedFilter(query.Status) ? false : null;

        var result = await incidentRepository.ListAsync(
            currentUser.TenantId,
            new IncidentListFilter(query.EndpointId, isOpen, query.From, query.To),
            page,
            pageSize,
            cancellationToken);

        var now = timeProvider.GetUtcNow();
        return Result.Success(
            new IncidentPageDto(
                result.Items.Select(view => IncidentDto.FromView(view, now)).ToList(),
                page,
                pageSize,
                result.Total));
    }
}
