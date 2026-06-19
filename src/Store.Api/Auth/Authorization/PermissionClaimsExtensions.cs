using System.Security.Claims;
using Store.Application.Admin.Authorization;
using Store.Domain.Admin;

namespace Store.Api.Auth.Authorization;

public static class PermissionClaimsExtensions
{
    /// <summary>
    /// True quando alguma role administrativa do principal concede a permissão.
    /// Usado nos endpoints dual-use (cliente/admin) para decidir se o staff pode
    /// bypassar o ownership — respeitando a matriz (ex.: Logística não lê clientes).
    /// </summary>
    public static bool HasPermission(this ClaimsPrincipal user, Permission permission)
    {
        foreach (var claim in user.FindAll(ClaimTypes.Role))
        {
            if (Enum.TryParse<AdminRole>(claim.Value, ignoreCase: false, out var role) &&
                RolePermissions.Has(role, permission))
            {
                return true;
            }
        }

        return false;
    }
}
