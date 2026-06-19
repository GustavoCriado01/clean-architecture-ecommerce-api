using Microsoft.AspNetCore.Authorization;
using Store.Application.Admin.Authorization;

namespace Store.Api.Auth.Authorization;

/// <summary>
/// Exige uma <see cref="Permission"/> específica no endpoint. Por baixo é um
/// <see cref="AuthorizeAttribute"/> cujo nome de policy é <c>perm:{Permission}</c>;
/// o <see cref="PermissionPolicyProvider"/> materializa a policy sob demanda e o
/// <see cref="PermissionAuthorizationHandler"/> resolve a role do token para o
/// conjunto de permissões.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "perm:";

    public RequirePermissionAttribute(Permission permission)
    {
        Permission = permission;
        Policy = PolicyPrefix + permission;
    }

    public Permission Permission { get; }

    public static bool TryParse(string policyName, out Permission permission)
    {
        permission = default;
        if (!policyName.StartsWith(PolicyPrefix, StringComparison.Ordinal))
            return false;
        return Enum.TryParse(policyName.AsSpan(PolicyPrefix.Length), ignoreCase: false, out permission);
    }
}
