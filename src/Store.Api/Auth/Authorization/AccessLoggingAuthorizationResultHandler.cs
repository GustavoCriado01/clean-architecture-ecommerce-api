using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Store.Application.Abstractions.Auditing;
using Store.Domain.Admin;

namespace Store.Api.Auth.Authorization;

/// <summary>
/// Intercepta o resultado da autorização para registrar tentativas de acesso a
/// rotas administrativas que falharam: <b>401</b> (sem autenticação) ou <b>403</b>
/// (sem permissão/role). Não altera a resposta — apenas registra e delega ao
/// handler padrão. As rotas <c>/api/admin/auth/*</c> (login) são excluídas:
/// login falho é registrado no próprio handler de login.
/// </summary>
internal sealed class AccessLoggingAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private static readonly AuthorizationMiddlewareResultHandler Default = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Succeeded && IsProtectedAdminPath(context.Request.Path))
        {
            var logger = context.RequestServices.GetService<IAdminAccessLogger>();
            if (logger is not null)
            {
                var authenticated = context.User.Identity?.IsAuthenticated == true;
                var @event = authenticated ? AdminAccessEvent.AccessDenied : AdminAccessEvent.Unauthenticated;
                var reason = authenticated ? "forbidden" : "unauthenticated";
                var email = context.User.FindFirstValue(ClaimTypes.Email);
                Guid? adminId = Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                    ? id
                    : null;

                await logger.LogAsync(@event, email, adminId, reason, context.RequestAborted);
            }
        }

        await Default.HandleAsync(next, context, policy, authorizeResult);
    }

    private static bool IsProtectedAdminPath(PathString path) =>
        path.StartsWithSegments("/api/admin", StringComparison.OrdinalIgnoreCase)
        && !path.StartsWithSegments("/api/admin/auth", StringComparison.OrdinalIgnoreCase);
}
