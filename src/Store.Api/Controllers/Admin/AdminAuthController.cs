using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Store.Api.Auth;
using Store.Api.Auth.Authorization;
using Store.Api.Settings;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Commands;
using Store.Application.Admin.Dtos;
using Store.Application.Admin.Queries;
using Store.Application.Auth.Commands;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Autenticação EXCLUSIVA de usuários administrativos — separada do login da
/// loja (<c>/api/auth/login</c>). Emite JWT com a role "Admin" (marcador de staff,
/// compatível com endpoints CustomerOrAdmin) + a role específica do perfil
/// (ex.: "Administrator"), usada pelas permissões.
/// </summary>
[ApiController]
[Route("api/admin/auth")]
public sealed class AdminAuthController : ControllerBase
{
    private readonly JwtTokenService _tokens;

    public AdminAuthController(JwtTokenService tokens)
    {
        _tokens = tokens;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingOptions.AdminLoginPolicy)]
    public async Task<ActionResult<AdminAuthSessionResponse>> Login(
        [FromBody] AdminLoginCommand command,
        [FromServices] ICommandHandler<AdminLoginCommand, AuthenticatedAdminDto> handler,
        CancellationToken cancellationToken)
    {
        try
        {
            var admin = await handler.HandleAsync(command, cancellationToken);
            // 2FA ativo: senha correta, mas o login só conclui após o segundo
            // fator. Devolve um desafio curto em vez da sessão definitiva.
            if (admin.TwoFactorEnabled)
            {
                var (challenge, expiresAt) = _tokens.GenerateTwoFactorChallenge(admin.Id, admin.Email);
                return Ok(new AdminTwoFactorChallengeResponse(true, challenge, expiresAt));
            }
            return Ok(BuildSession(admin));
        }
        catch (InvalidCredentialsException)
        {
            return Problem(
                title: "Credenciais inválidas.",
                statusCode: StatusCodes.Status401Unauthorized);
        }
        catch (InactiveAdminAccountException ex)
        {
            // Senha correta, conta inativa: 403 com motivo claro (não é 401
            // genérico). Permite ao operador entender que basta reativar a conta.
            var problem = new ProblemDetails
            {
                Title = "Conta inativa.",
                Detail = ex.Message,
                Status = StatusCodes.Status403Forbidden,
            };
            problem.Extensions["code"] = "account_inactive";
            return new ObjectResult(problem) { StatusCode = StatusCodes.Status403Forbidden };
        }
    }

    [HttpGet("me")]
    [Authorize(Roles = "Admin")]
    [AllowPendingPasswordChange]
    public async Task<ActionResult<AuthenticatedAdminDto>> Me(
        [FromServices] IQueryHandler<GetAdminMeQuery, AuthenticatedAdminDto> handler,
        CancellationToken cancellationToken)
    {
        var admin = await handler.HandleAsync(new GetAdminMeQuery(), cancellationToken);
        return Ok(admin);
    }

    /// <summary>
    /// Troca de senha do próprio admin (cobre a troca obrigatória do primeiro
    /// acesso). Retorna uma sessão nova já SEM o flag de troca pendente.
    /// </summary>
    [HttpPost("change-password")]
    [Authorize(Roles = "Admin")]
    [AllowPendingPasswordChange]
    public async Task<ActionResult<AdminAuthSessionResponse>> ChangePassword(
        [FromBody] ChangeAdminPasswordCommand command,
        [FromServices] ICommandHandler<ChangeAdminPasswordCommand> handler,
        [FromServices] IQueryHandler<GetAdminMeQuery, AuthenticatedAdminDto> meHandler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(command, cancellationToken);
        var admin = await meHandler.HandleAsync(new GetAdminMeQuery(), cancellationToken);
        return Ok(BuildSession(admin));
    }

    /// <summary>
    /// Segunda etapa do login quando o admin tem 2FA: troca o desafio + código por
    /// uma sessão definitiva. Mensagens específicas em vez de "Erro de validação".
    /// </summary>
    [HttpPost("2fa")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingOptions.AdminLoginPolicy)]
    public async Task<ActionResult<AdminAuthSessionResponse>> VerifyTwoFactor(
        [FromBody] AdminTwoFactorVerifyRequest request,
        [FromServices] ICommandHandler<VerifyAdminTwoFactorCommand, AuthenticatedAdminDto> handler,
        CancellationToken cancellationToken)
    {
        var adminId = _tokens.ValidateTwoFactorChallenge(request.ChallengeToken ?? string.Empty);
        if (adminId is null)
            return Problem(
                title: "Desafio 2FA inválido ou expirado. Faça login novamente.",
                statusCode: StatusCodes.Status401Unauthorized);

        try
        {
            var admin = await handler.HandleAsync(
                new VerifyAdminTwoFactorCommand(adminId.Value, request.Code ?? string.Empty), cancellationToken);
            return Ok(BuildSession(admin));
        }
        catch (InvalidTwoFactorCodeException ex)
        {
            return TwoFactorCodeProblem(ex, StatusCodes.Status401Unauthorized);
        }
        catch (InvalidCredentialsException)
        {
            return Problem(title: "Credenciais inválidas.", statusCode: StatusCodes.Status401Unauthorized);
        }
    }

    /// <summary>Inicia a configuração do 2FA: gera o segredo e a URI do QR Code.</summary>
    [HttpPost("2fa/setup")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<TwoFactorSetupDto>> SetupTwoFactor(
        [FromServices] ICommandHandler<StartTwoFactorSetupCommand, TwoFactorSetupDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new StartTwoFactorSetupCommand(), cancellationToken);
        return Ok(dto);
    }

    /// <summary>Confirma e ativa o 2FA; devolve os códigos de backup (uma vez).</summary>
    [HttpPost("2fa/confirm")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<TwoFactorConfirmedDto>> ConfirmTwoFactor(
        [FromBody] AdminTwoFactorCodeRequest request,
        [FromServices] ICommandHandler<ConfirmTwoFactorSetupCommand, TwoFactorConfirmedDto> handler,
        CancellationToken cancellationToken)
    {
        try
        {
            var dto = await handler.HandleAsync(new ConfirmTwoFactorSetupCommand(request.Code ?? string.Empty), cancellationToken);
            return Ok(dto);
        }
        catch (InvalidTwoFactorCodeException ex)
        {
            return TwoFactorCodeProblem(ex, StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Desativa o 2FA do admin autenticado após validar um código.</summary>
    [HttpPost("2fa/disable")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DisableTwoFactor(
        [FromBody] AdminTwoFactorCodeRequest request,
        [FromServices] ICommandHandler<DisableTwoFactorCommand> handler,
        CancellationToken cancellationToken)
    {
        try
        {
            await handler.HandleAsync(new DisableTwoFactorCommand(request.Code ?? string.Empty), cancellationToken);
            return NoContent();
        }
        catch (InvalidTwoFactorCodeException ex)
        {
            return TwoFactorCodeProblem(ex, StatusCodes.Status400BadRequest);
        }
    }

    private ObjectResult TwoFactorCodeProblem(InvalidTwoFactorCodeException ex, int statusCode)
    {
        var problem = new ProblemDetails
        {
            Title = "Código de verificação inválido.",
            Detail = ex.Message,
            Status = statusCode,
        };
        problem.Extensions["code"] = "invalid_2fa_code";
        return new ObjectResult(problem) { StatusCode = statusCode };
    }

    private AdminAuthSessionResponse BuildSession(AuthenticatedAdminDto admin)
    {
        var roles = new[] { "Admin", admin.Role.ToString() };
        var extraClaims = new List<Claim> { new(ClaimTypes.Name, admin.Name) };
        if (admin.MustChangePassword)
            extraClaims.Add(new Claim(MustChangePasswordClaim.Type, MustChangePasswordClaim.TrueValue));

        var (token, expiresAt) = _tokens.Generate(admin.Id, admin.Email, roles, extraClaims);

        return new AdminAuthSessionResponse(
            token, expiresAt, admin.Id, admin.Name, admin.Email,
            admin.Role.ToString(), admin.RoleLabel, admin.MustChangePassword);
    }
}

public sealed record AdminAuthSessionResponse(
    string Token,
    DateTime ExpiresAt,
    Guid UserId,
    string Name,
    string Email,
    string Role,
    string RoleLabel,
    bool MustChangePassword);

/// <summary>Resposta do login quando o admin tem 2FA: pede o segundo fator.</summary>
public sealed record AdminTwoFactorChallengeResponse(
    bool TwoFactorRequired,
    string ChallengeToken,
    DateTime ExpiresAt);

public sealed record AdminTwoFactorVerifyRequest(string? ChallengeToken, string? Code);
public sealed record AdminTwoFactorCodeRequest(string? Code);
