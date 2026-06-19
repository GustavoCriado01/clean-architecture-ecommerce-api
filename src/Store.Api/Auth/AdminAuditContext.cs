using System.Security.Claims;
using Store.Api.Middleware;
using Store.Application.Abstractions.Auditing;
using Store.Domain.Admin;

namespace Store.Api.Auth;

/// <summary>
/// Implementa <see cref="IAdminAuditContext"/> sobre o HttpContext: extrai o ator
/// admin das claims (id, nome, e-mail, role ESPECÍFICA) e o contexto da requisição
/// (IP, user-agent, correlation id). É "admin" quando alguma claim de role casa com
/// um <see cref="AdminRole"/> (o marcador genérico "Admin" não conta).
/// </summary>
internal sealed class AdminAuditContext : IAdminAuditContext
{
    private readonly IHttpContextAccessor _accessor;

    public AdminAuditContext(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private ClaimsPrincipal? User => _accessor.HttpContext?.User;

    public AdminRole? Role
    {
        get
        {
            if (User is null) return null;
            foreach (var claim in User.FindAll(ClaimTypes.Role))
                if (Enum.TryParse<AdminRole>(claim.Value, ignoreCase: false, out var role))
                    return role;
            return null;
        }
    }

    public bool IsAdmin => Role is not null && AdminUserId is not null;

    public Guid? AdminUserId =>
        Guid.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string? Name => User?.FindFirstValue(ClaimTypes.Name);

    public string? Email => User?.FindFirstValue(ClaimTypes.Email);

    public string? IpAddress => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent => _accessor.HttpContext?.Request.Headers.UserAgent.ToString();

    public string? CorrelationId
    {
        get
        {
            var ctx = _accessor.HttpContext;
            if (ctx is null) return null;
            if (ctx.Response.Headers.TryGetValue(CorrelationIdMiddleware.HeaderName, out var outgoing) &&
                !string.IsNullOrWhiteSpace(outgoing.ToString()))
                return outgoing.ToString();
            return ctx.Request.Headers.TryGetValue(CorrelationIdMiddleware.HeaderName, out var incoming)
                ? incoming.ToString()
                : null;
        }
    }
}
