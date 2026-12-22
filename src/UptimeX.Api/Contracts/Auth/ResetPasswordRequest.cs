namespace UptimeX.Api.Contracts.Auth;

public sealed record ResetPasswordRequest(string? Token, string? NewPassword);
