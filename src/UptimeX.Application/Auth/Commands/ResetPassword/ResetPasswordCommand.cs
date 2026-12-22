namespace UptimeX.Application.Auth.Commands.ResetPassword;

public sealed record ResetPasswordCommand(string? Token, string? NewPassword);
