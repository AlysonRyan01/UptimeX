namespace UptimeX.Application.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;

    public int RefreshReuseToleranceSeconds { get; set; } = 10;

    public int ResetTokenMinutes { get; set; } = 60;

    public int MaxFailedLoginAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    public string FrontendBaseUrl { get; set; } = "http://localhost:5173";
}
