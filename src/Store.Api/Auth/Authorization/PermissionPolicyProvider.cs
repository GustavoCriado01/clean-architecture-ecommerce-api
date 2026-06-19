using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Store.Api.Auth.Authorization;

/// <summary>
/// Materializa policies <c>perm:{Permission}</c> sob demanda (não precisamos
/// registrar uma policy por permissão no Program.cs). Qualquer outro nome de
/// policy (ex.: <c>AdminOnly</c>, <c>CustomerOrAdmin</c>) é delegado ao provider
/// padrão — preservando o comportamento existente.
/// </summary>
public sealed class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallback;

    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    {
        _fallback = new DefaultAuthorizationPolicyProvider(options);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (RequirePermissionAttribute.TryParse(policyName, out var permission))
        {
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(permission))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return _fallback.GetPolicyAsync(policyName);
    }
}
