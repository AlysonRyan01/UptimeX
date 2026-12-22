using FluentValidation;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Monitoring.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Monitoring.Queries.ListChecks;

public sealed record ListChecksQuery(
    Guid EndpointId,
    DateTimeOffset? From,
    DateTimeOffset? To,
    string? Result,
    int? StatusCode,
    int? Page,
    int? PageSize);

public sealed class ListChecksQueryValidator : AbstractValidator<ListChecksQuery>
{
    public ListChecksQueryValidator(TimeProvider timeProvider, MonitoringOptions options)
    {
        RuleFor(query => query).Custom((query, context) =>
        {
            var earliest = timeProvider.GetUtcNow().AddDays(-options.RetentionDays);

            if (query.Page is <= 0)
            {
                context.AddFailure("page", "A página deve ser maior ou igual a 1.");
            }

            if (query.PageSize is < 1 or > 100)
            {
                context.AddFailure("pageSize", "O tamanho da página deve estar entre 1 e 100.");
            }

            if (query.From.HasValue && query.To.HasValue && query.From > query.To)
            {
                context.AddFailure("from", "A data inicial não pode ser posterior à data final.");
            }

            if (query.From.HasValue && query.From < earliest)
            {
                context.AddFailure("from", $"O período não pode ser anterior à retenção de {options.RetentionDays} dias.");
            }

            if (query.To.HasValue && query.To < earliest)
            {
                context.AddFailure("to", $"O período não pode ser anterior à retenção de {options.RetentionDays} dias.");
            }

            if (query.Result is not null && !IsSuccessFilter(query.Result) && !IsFailureFilter(query.Result))
            {
                context.AddFailure("result", "O resultado deve ser 'success' ou 'failure'.");
            }

            if (query.StatusCode is < 100 or > 599)
            {
                context.AddFailure("statusCode", "O código de status deve estar entre 100 e 599.");
            }
        });
    }

    public static bool IsSuccessFilter(string? result) =>
        string.Equals(result, "success", StringComparison.OrdinalIgnoreCase);

    public static bool IsFailureFilter(string? result) =>
        string.Equals(result, "failure", StringComparison.OrdinalIgnoreCase);
}

public sealed class ListChecksHandler(
    ListChecksQueryValidator validator,
    IEndpointRepository endpointRepository,
    ICheckResultRepository checkResultRepository,
    ICurrentUser currentUser)
{
    public async Task<Result<CheckHistoryDto>> HandleAsync(
        ListChecksQuery query,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(query, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<CheckHistoryDto>(validationError);
        }

        var endpoint = await endpointRepository.GetByIdAsync(
            currentUser.TenantId,
            query.EndpointId,
            cancellationToken);

        if (endpoint is null)
        {
            return Result.Failure<CheckHistoryDto>(Error.NotFound());
        }

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? 20;
        bool? isSuccess = ListChecksQueryValidator.IsSuccessFilter(query.Result)
            ? true
            : ListChecksQueryValidator.IsFailureFilter(query.Result) ? false : null;

        var history = await checkResultRepository.ListAsync(
            currentUser.TenantId,
            endpoint.Id,
            new CheckHistoryFilter(query.From, query.To, isSuccess, query.StatusCode),
            page,
            pageSize,
            cancellationToken);

        var failures = history.Total - history.Successes;
        var summary = new CheckSummaryDto(
            history.Total,
            history.Successes,
            failures,
            history.Total == 0 ? null : Math.Round(history.Successes * 100.0 / history.Total, 2),
            history.AverageResponseTimeMs is { } avg ? Math.Round(avg, 1) : null);

        return Result.Success(
            new CheckHistoryDto(
                history.Items.Select(CheckResultDto.From).ToList(),
                page,
                pageSize,
                history.Total,
                summary));
    }
}
