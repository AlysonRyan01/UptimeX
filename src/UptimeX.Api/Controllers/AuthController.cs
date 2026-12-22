using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UptimeX.Api.Contracts.Auth;
using UptimeX.Api.Extensions;
using UptimeX.Api.Security;
using UptimeX.Application.Auth.Commands.ForgotPassword;
using UptimeX.Application.Auth.Commands.Login;
using UptimeX.Application.Auth.Commands.Logout;
using UptimeX.Application.Auth.Commands.Refresh;
using UptimeX.Application.Auth.Commands.Register;
using UptimeX.Application.Auth.Commands.ResetPassword;
using UptimeX.Application.Auth.Dtos;
using UptimeX.Application.Auth.Queries.GetMe;

namespace UptimeX.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    RegisterHandler registerHandler,
    LoginHandler loginHandler,
    GetMeHandler getMeHandler,
    RefreshHandler refreshHandler,
    LogoutHandler logoutHandler,
    ForgotPasswordHandler forgotPasswordHandler,
    ResetPasswordHandler resetPasswordHandler) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.CredentialsPolicy)]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await registerHandler.HandleAsync(
            new RegisterCommand(
                request.Name,
                request.Email,
                request.WhatsAppNumber,
                request.Password,
                request.OrganizationName),
            cancellationToken);

        if (result.IsFailure)
        {
            return this.ToProblemResult(result.Error);
        }

        RefreshTokenCookie.Write(Response, result.Value.RefreshToken, result.Value.RefreshExpiresAtUtc);
        return Created("/api/v1/auth/me", result.Value.Result);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.CredentialsPolicy)]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await loginHandler.HandleAsync(
            new LoginCommand(request.Email, request.Password),
            cancellationToken);

        if (result.IsFailure)
        {
            return this.ToProblemResult(result.Error);
        }

        RefreshTokenCookie.Write(Response, result.Value.RefreshToken, result.Value.RefreshExpiresAtUtc);
        return Ok(result.Value.Result);
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var result = await getMeHandler.HandleAsync(new GetMeQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        var result = await refreshHandler.HandleAsync(
            new RefreshCommand(RefreshTokenCookie.Read(Request)),
            cancellationToken);

        if (result.IsFailure)
        {
            RefreshTokenCookie.Clear(Response);
            return this.ToProblemResult(result.Error);
        }

        RefreshTokenCookie.Write(Response, result.Value.RefreshToken, result.Value.RefreshExpiresAtUtc);
        return Ok(result.Value.Result);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await logoutHandler.HandleAsync(new LogoutCommand(RefreshTokenCookie.Read(Request)), cancellationToken);
        RefreshTokenCookie.Clear(Response);
        return NoContent();
    }

    [HttpPost("password/forgot")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RecoveryPolicy)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await forgotPasswordHandler.HandleAsync(
            new ForgotPasswordCommand(request.Email),
            cancellationToken);

        return result.IsFailure ? this.ToProblemResult(result.Error) : Accepted();
    }

    [HttpPost("password/reset")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RecoveryPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await resetPasswordHandler.HandleAsync(
            new ResetPasswordCommand(request.Token, request.NewPassword),
            cancellationToken);

        if (result.IsFailure)
        {
            return this.ToProblemResult(result.Error);
        }

        RefreshTokenCookie.Clear(Response);
        return NoContent();
    }
}
