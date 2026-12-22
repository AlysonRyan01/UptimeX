using Microsoft.AspNetCore.Identity;
using UptimeX.Application.Abstractions;

namespace UptimeX.Infrastructure.Security;

/// <summary>PBKDF2 com salt aleatório por hash, via PasswordHasher do framework.</summary>
public sealed class PasswordHasherAdapter : IPasswordHasher
{
    private static readonly object User = new();
    private readonly PasswordHasher<object> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(User, password);

    public PasswordVerification Verify(string passwordHash, string password) =>
        _hasher.VerifyHashedPassword(User, passwordHash, password) switch
        {
            PasswordVerificationResult.Success => PasswordVerification.Success,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordVerification.SuccessRehashNeeded,
            _ => PasswordVerification.Failed
        };
}
