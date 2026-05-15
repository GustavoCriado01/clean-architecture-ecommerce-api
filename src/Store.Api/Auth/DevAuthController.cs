using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Store.Api.Auth;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public sealed class DevAuthController : ControllerBase
{
    private readonly JwtTokenService _tokens;
    private readonly IHostEnvironment _env;

    public DevAuthController(JwtTokenService tokens, IHostEnvironment env)
    {
        _tokens = tokens;
        _env = env;
    }

    /// <summary>
    /// MOCK DE DESENVOLVIMENTO. Gera um JWT a partir dos dados informados.
    /// Indisponível fora do ambiente Development.
    /// </summary>
    [HttpPost("dev-token")]
    public ActionResult<DevTokenResponse> Issue([FromBody] DevTokenRequest request)
    {
        if (!_env.IsDevelopment())
            return NotFound();

        var role = string.IsNullOrWhiteSpace(request.Role) ? "Customer" : request.Role.Trim();
        if (!string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(role, "Customer", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "Role deve ser 'Admin' ou 'Customer'." });

        var customerId = request.CustomerId == Guid.Empty ? Guid.NewGuid() : request.CustomerId;
        var (token, expiresAt) = _tokens.Generate(customerId, request.Email, role);
        return Ok(new DevTokenResponse(token, expiresAt, customerId, role));
    }
}

public sealed record DevTokenRequest(Guid CustomerId, string Email, string? Role);
public sealed record DevTokenResponse(string Token, DateTime ExpiresAt, Guid CustomerId, string Role);
