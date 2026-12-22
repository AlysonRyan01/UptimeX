using UptimeX.Domain.Common;

namespace UptimeX.Domain.Entities;

public sealed class Organization
{
    public const int MaxNameLength = 100;

    private Organization()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Result<Organization> Create(string? name, DateTimeOffset now)
    {
        var normalized = name?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return Result.Failure<Organization>(
                Error.Validation("organizationName", "O nome da organização é obrigatório."));
        }

        if (normalized.Length > MaxNameLength)
        {
            return Result.Failure<Organization>(
                Error.Validation("organizationName", "O nome da organização deve ter no máximo 100 caracteres."));
        }

        return Result.Success(new Organization
        {
            Id = Guid.CreateVersion7(),
            Name = normalized,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
    }
}
