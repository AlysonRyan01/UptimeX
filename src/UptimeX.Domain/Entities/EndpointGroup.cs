using UptimeX.Domain.Common;

namespace UptimeX.Domain.Entities;

public sealed class EndpointGroup
{
    public const int MaxNameLength = 80;
    public const int MaxDescriptionLength = 255;

    private EndpointGroup()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Result<EndpointGroup> Create(
        Guid tenantId,
        string? name,
        string? description,
        DateTimeOffset now)
    {
        var error = Validate(name, description, out var normalizedName, out var normalizedDescription);
        if (error is not null)
        {
            return Result.Failure<EndpointGroup>(error);
        }

        if (tenantId == Guid.Empty)
        {
            return Result.Failure<EndpointGroup>(
                Error.Validation("tenantId", "O tenant é obrigatório."));
        }

        var group = new EndpointGroup
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            Name = normalizedName,
            NormalizedName = normalizedName.ToUpperInvariant(),
            Description = normalizedDescription,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        return Result.Success(group);
    }

    public Result Update(string? name, string? description, DateTimeOffset now)
    {
        var error = Validate(name, description, out var normalizedName, out var normalizedDescription);
        if (error is not null)
        {
            return Result.Failure(error);
        }

        Name = normalizedName;
        NormalizedName = normalizedName.ToUpperInvariant();
        Description = normalizedDescription;
        UpdatedAtUtc = now;

        return Result.Success();
    }

    private static Error? Validate(
        string? name,
        string? description,
        out string normalizedName,
        out string? normalizedDescription)
    {
        var errors = new Dictionary<string, List<string>>();

        normalizedName = name?.Trim() ?? string.Empty;
        if (normalizedName.Length == 0)
        {
            AddError(errors, "name", "O nome do grupo é obrigatório.");
        }
        else if (normalizedName.Length > MaxNameLength)
        {
            AddError(errors, "name", "O nome do grupo deve ter no máximo 80 caracteres.");
        }

        var trimmedDescription = description?.Trim();
        normalizedDescription = string.IsNullOrEmpty(trimmedDescription) ? null : trimmedDescription;
        if (normalizedDescription is { Length: > MaxDescriptionLength })
        {
            AddError(errors, "description", "A descrição deve ter no máximo 255 caracteres.");
        }

        if (errors.Count == 0)
        {
            return null;
        }

        return Error.Validation(
            "Dados inválidos.",
            errors.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()));
    }

    private static void AddError(Dictionary<string, List<string>> errors, string field, string message)
    {
        if (!errors.TryGetValue(field, out var messages))
        {
            messages = [];
            errors[field] = messages;
        }

        messages.Add(message);
    }
}
