using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Store.Api.Auth;
using Store.Api.Settings;
using Store.Application.Abstractions.Messaging;
using Store.Application.Auth.Commands;
using Store.Application.Auth.Dtos;
using Store.Application.Auth.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly JwtTokenService _tokens;

    public AuthController(JwtTokenService tokens)
    {
        _tokens = tokens;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<RegisterResponse>> Register(
        [FromBody] RegisterCommand command,
        [FromServices] ICommandHandler<RegisterCommand, RegisterResultDto> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        var response = new RegisterResponse(result.UserId, result.Email, result.EmailConfirmationRequired);
        return Created($"/api/customers/{result.UserId}", response);
    }

    [HttpPost("confirm-email")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthSessionResponse>> ConfirmEmail(
        [FromBody] ConfirmEmailCommand command,
        [FromServices] ICommandHandler<ConfirmEmailCommand, AuthenticatedUserDto> handler,
        CancellationToken cancellationToken)
    {
        var user = await handler.HandleAsync(command, cancellationToken);
        return Ok(BuildSession(user));
    }

    [HttpPost("resend-confirmation-code")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingOptions.EmailResendPolicy)]
    public async Task<IActionResult> ResendConfirmationCode(
        [FromBody] ResendConfirmationCodeCommand command,
        [FromServices] ICommandHandler<ResendConfirmationCodeCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(command, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// BUGFIX SPRINT — recuperação de senha. Resposta sempre neutra para evitar
    /// vazar quais e-mails estão cadastrados (account enumeration).
    /// </summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingOptions.PasswordResetPolicy)]
    public async Task<ActionResult<NeutralMessageResponse>> ForgotPassword(
        [FromBody] ForgotPasswordCommand command,
        [FromServices] ICommandHandler<ForgotPasswordCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(command, cancellationToken);
        return Ok(new NeutralMessageResponse(
            "Se o e-mail estiver cadastrado, enviaremos as instruções."));
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingOptions.PasswordResetPolicy)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordCommand command,
        [FromServices] ICommandHandler<ResetPasswordCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(command, cancellationToken);
        return NoContent();
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingOptions.CustomerLoginPolicy)]
    public async Task<ActionResult<AuthSessionResponse>> Login(
        [FromBody] LoginCommand command,
        [FromServices] ICommandHandler<LoginCommand, AuthenticatedUserDto> handler,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await handler.HandleAsync(command, cancellationToken);
            return Ok(BuildSession(user));
        }
        catch (InvalidCredentialsException)
        {
            // Generic 401 — never leak whether the email exists. Returned as
            // ProblemDetails so the frontend ApiError can surface the title.
            return Problem(
                title: "Credenciais inválidas.",
                statusCode: StatusCodes.Status401Unauthorized);
        }
    }

    [HttpGet("me")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<ActionResult<AuthenticatedUserDto>> Me(
        [FromServices] IQueryHandler<GetMeQuery, AuthenticatedUserDto> handler,
        CancellationToken cancellationToken)
    {
        var user = await handler.HandleAsync(new GetMeQuery(), cancellationToken);
        return Ok(user);
    }

    private AuthSessionResponse BuildSession(AuthenticatedUserDto user)
    {
        var (token, expiresAt) = _tokens.Generate(user.UserId, user.Email, user.Role);
        return new AuthSessionResponse(
            token, expiresAt, user.UserId, user.Email, user.Role, user.Name,
            user.EmailConfirmed, user.PurchaseBlocked);
    }
}

public sealed record AuthSessionResponse(
    string Token,
    DateTime ExpiresAt,
    Guid UserId,
    string Email,
    string Role,
    string Name,
    bool EmailConfirmed,
    bool PurchaseBlocked);

public sealed record RegisterResponse(
    Guid UserId,
    string Email,
    bool EmailConfirmationRequired);

public sealed record NeutralMessageResponse(string Message);
