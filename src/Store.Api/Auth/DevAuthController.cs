using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Controllers;
using Store.Application.Abstractions.Persistence;
using Store.Domain.ValueObjects;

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

    /// <summary>
    /// MOCK DE DESENVOLVIMENTO. Confirma o e-mail de um Customer sem exigir
    /// código — útil para o guest checkout em DEV, onde o usuário não tem
    /// inbox real. Emite o JWT igual ao endpoint <c>confirm-email</c>.
    /// Indisponível fora do ambiente Development.
    /// </summary>
    [HttpPost("dev-confirm-email")]
    public async Task<ActionResult<AuthSessionResponse>> DevConfirmEmail(
        [FromBody] DevConfirmEmailRequest request,
        [FromServices] ICustomerRepository customers,
        [FromServices] IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        if (!_env.IsDevelopment())
            return NotFound();
        if (string.IsNullOrWhiteSpace(request.Email))
            return BadRequest(new { error = "Email é obrigatório." });

        var emailVo = new Email(request.Email.Trim());
        var customer = await customers.GetByEmailAsync(emailVo.Value, cancellationToken);
        if (customer is null) return NotFound();

        if (!customer.IsEmailConfirmed) customer.MarkEmailAsConfirmed();
        customers.Update(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var (token, expiresAt) = _tokens.Generate(customer.Id, customer.Email.Value, customer.Role);
        // Dev login marca o e-mail como confirmado acima → sem bloqueio.
        return Ok(new AuthSessionResponse(
            token, expiresAt, customer.Id, customer.Email.Value, customer.Role, customer.Name,
            EmailConfirmed: true, PurchaseBlocked: false));
    }
}

public sealed record DevTokenRequest(Guid CustomerId, string Email, string? Role);
public sealed record DevTokenResponse(string Token, DateTime ExpiresAt, Guid CustomerId, string Role);

public sealed record DevConfirmEmailRequest(string Email);
