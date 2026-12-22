using System.Text.RegularExpressions;
using UptimeX.Domain.Common;

namespace UptimeX.Domain.Entities;

public sealed partial class User
{
    public const int MaxNameLength = 100;
    public const int MaxEmailLength = 254;
    public const int MinWhatsAppDigits = 8;
    public const int MaxWhatsAppDigits = 15;

    private User()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrganizationId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string NormalizedEmail { get; private set; } = string.Empty;

    public string WhatsAppNumber { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockoutEndUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static string NormalizeEmail(string? email) => (email ?? string.Empty).Trim().ToUpperInvariant();

    public static bool IsValidEmail(string? email)
    {
        var trimmed = email?.Trim() ?? string.Empty;
        return trimmed.Length is > 0 and <= MaxEmailLength && EmailPattern().IsMatch(trimmed);
    }

    /// <summary>Remove espaços, +, - e parênteses; o resultado só é válido com 8 a 15 dígitos.</summary>
    public static string NormalizeWhatsApp(string? number) =>
        new((number ?? string.Empty).Where(character => character is not (' ' or '+' or '-' or '(' or ')')).ToArray());

    public static bool IsValidWhatsApp(string? normalizedNumber) =>
        normalizedNumber is { Length: >= MinWhatsAppDigits and <= MaxWhatsAppDigits }
        && normalizedNumber.All(char.IsAsciiDigit);

    public static Result<User> Register(
        Guid organizationId,
        string? name,
        string? email,
        string? whatsAppNumber,
        string passwordHash,
        DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();

        var normalizedName = name?.Trim() ?? string.Empty;
        if (normalizedName.Length == 0)
        {
            errors["name"] = ["O nome é obrigatório."];
        }
        else if (normalizedName.Length > MaxNameLength)
        {
            errors["name"] = ["O nome deve ter no máximo 100 caracteres."];
        }

        if (!IsValidEmail(email))
        {
            errors["email"] = ["Informe um e-mail válido, com até 254 caracteres."];
        }

        var normalizedWhatsApp = NormalizeWhatsApp(whatsAppNumber);
        if (!IsValidWhatsApp(normalizedWhatsApp))
        {
            errors["whatsAppNumber"] =
                ["Informe o WhatsApp com código do país e de 8 a 15 dígitos."];
        }

        if (organizationId == Guid.Empty)
        {
            errors["organizationId"] = ["A organização é obrigatória."];
        }

        if (errors.Count > 0)
        {
            return Result.Failure<User>(Error.Validation("Dados inválidos.", errors));
        }

        var trimmedEmail = email!.Trim();
        return Result.Success(new User
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = organizationId,
            Name = normalizedName,
            Email = trimmedEmail,
            NormalizedEmail = NormalizeEmail(trimmedEmail),
            WhatsAppNumber = normalizedWhatsApp,
            PasswordHash = passwordHash,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
    }

    public bool IsLockedOut(DateTimeOffset now) => LockoutEndUtc is { } end && end > now;

    /// <summary>Conta uma falha de login e bloqueia a conta ao atingir o limite configurado.</summary>
    public void RegisterFailedLogin(DateTimeOffset now, int maxAttempts, TimeSpan lockoutDuration)
    {
        // Um bloqueio já vencido inicia um novo ciclo de contagem.
        if (LockoutEndUtc is { } end && end <= now)
        {
            FailedLoginCount = 0;
            LockoutEndUtc = null;
        }

        FailedLoginCount++;
        if (FailedLoginCount >= maxAttempts)
        {
            LockoutEndUtc = now + lockoutDuration;
        }

        UpdatedAtUtc = now;
    }

    public void RegisterSuccessfulLogin(DateTimeOffset now)
    {
        FailedLoginCount = 0;
        LockoutEndUtc = null;
        UpdatedAtUtc = now;
    }

    /// <summary>Grava um novo hash de senha (rehash ou redefinição) e limpa falhas e bloqueio.</summary>
    public void ChangePasswordHash(string passwordHash, DateTimeOffset now)
    {
        PasswordHash = passwordHash;
        FailedLoginCount = 0;
        LockoutEndUtc = null;
        UpdatedAtUtc = now;
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();
}
