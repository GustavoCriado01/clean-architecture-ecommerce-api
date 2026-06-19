using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Store.Application.Admin.Authorization;
using Store.Domain.Admin;

namespace Store.Api.Auth.Authorization;

/// <summary>
/// Resolve a permissão exigida a partir da role do token. A role administrativa
/// viaja na claim <see cref="ClaimTypes.Role"/> como o nome do <see cref="AdminRole"/>
/// (ex.: "Administrator"). Tokens de cliente carregam "Customer", que não casa com
/// nenhum <see cref="AdminRole"/> → nenhuma permissão administrativa concedida.
/// </summary>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        foreach (var claim in context.User.FindAll(ClaimTypes.Role))
        {
            if (Enum.TryParse<AdminRole>(claim.Value, ignoreCase: false, out var role) &&
                RolePermissions.Has(role, requirement.Permission))
            {
                context.Succeed(requirement);
                break;
            }
        }

        return Task.CompletedTask;
    }
}
