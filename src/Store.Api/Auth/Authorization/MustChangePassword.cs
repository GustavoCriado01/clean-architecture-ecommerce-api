using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Store.Api.Auth.Authorization;

/// <summary>
/// Claim adicionada ao JWT do admin quando há senha temporária pendente de troca.
/// </summary>
public static class MustChangePasswordClaim
{
    public const string Type = "mcp";
    public const string TrueValue = "true";
}

/// <summary>
/// Marca endpoints liberados mesmo quando o admin tem troca de senha pendente
/// (ex.: a própria troca de senha, o "me" e o logout).
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public sealed class AllowPendingPasswordChangeAttribute : Attribute
{
}

/// <summary>
/// Enquanto o admin não trocar a senha temporária, bloqueia todos os endpoints
/// (403 <c>must_change_password</c>) exceto os marcados com
/// <see cref="AllowPendingPasswordChangeAttribute"/>. Não afeta clientes da loja.
/// </summary>
public sealed class MustChangePasswordActionFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        var pending = user.Identity?.IsAuthenticated == true &&
                      user.FindFirstValue(MustChangePasswordClaim.Type) == MustChangePasswordClaim.TrueValue;

        if (pending && !AllowsPending(context))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Troca de senha obrigatória",
                Detail = "Defina uma nova senha antes de continuar.",
                Extensions = { ["code"] = "must_change_password" },
            })
            {
                StatusCode = StatusCodes.Status403Forbidden,
                ContentTypes = { "application/problem+json" },
            };
            return;
        }

        await next();
    }

    private static bool AllowsPending(ActionExecutingContext context) =>
        context.ActionDescriptor.EndpointMetadata
            .OfType<AllowPendingPasswordChangeAttribute>()
            .Any();
}
