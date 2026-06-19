using Store.Api.Middleware;
using Store.Application.Abstractions.Auditing;

namespace Store.Api.Auth;

/// <summary>
/// Implementa <see cref="IAdminAccessContext"/> sobre o HttpContext: IP, user-agent,
/// path e correlation id da requisição. Independe de usuário autenticado (serve a
/// eventos de login falho/negado).
/// </summary>
internal sealed class AdminAccessContext : IAdminAccessContext
{
    private readonly IHttpContextAccessor _accessor;

    public AdminAccessContext(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    public string? IpAddress => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent => _accessor.HttpContext?.Request.Headers.UserAgent.ToString();

    public string? Path => _accessor.HttpContext?.Request.Path.Value;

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
