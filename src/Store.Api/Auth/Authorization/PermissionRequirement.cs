using Microsoft.AspNetCore.Authorization;
using Store.Application.Admin.Authorization;

namespace Store.Api.Auth.Authorization;

public sealed class PermissionRequirement : IAuthorizationRequirement
{
    public PermissionRequirement(Permission permission) => Permission = permission;

    public Permission Permission { get; }
}
