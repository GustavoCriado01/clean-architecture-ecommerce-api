using Microsoft.Extensions.Options;
using Store.Api.Settings;

namespace Store.Api.Middleware;

/// <summary>
/// Adiciona headers de segurança em todas as respostas: <c>X-Content-Type-Options</c>,
/// <c>X-Frame-Options</c>, <c>Referrer-Policy</c>, <c>Permissions-Policy</c> e
/// <c>Content-Security-Policy</c> (esta isenta no Swagger, que precisa de
/// scripts/estilos próprios). HSTS é aplicado à parte (<c>UseHsts</c>), só em prod.
/// </summary>
internal sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;
    private readonly SecurityHeaderOptions _options;

    public SecurityHeadersMiddleware(RequestDelegate next, IOptions<SecurityHeaderOptions> options)
    {
        _next = next;
        _options = options.Value;
    }

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        headers["X-Content-Type-Options"] = "nosniff";

        if (!string.IsNullOrWhiteSpace(_options.FrameOptions))
            headers["X-Frame-Options"] = _options.FrameOptions;
        if (!string.IsNullOrWhiteSpace(_options.ReferrerPolicy))
            headers["Referrer-Policy"] = _options.ReferrerPolicy;
        if (!string.IsNullOrWhiteSpace(_options.PermissionsPolicy))
            headers["Permissions-Policy"] = _options.PermissionsPolicy;

        if (!string.IsNullOrWhiteSpace(_options.ContentSecurityPolicy) && !IsSwagger(context.Request.Path))
            headers["Content-Security-Policy"] = _options.ContentSecurityPolicy!;

        return _next(context);
    }

    private static bool IsSwagger(PathString path) =>
        path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase);
}
