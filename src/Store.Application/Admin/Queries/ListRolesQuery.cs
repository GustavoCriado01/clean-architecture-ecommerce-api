using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Admin.Dtos;
using Store.Domain.Admin;

namespace Store.Application.Admin.Queries;

/// <summary>
/// Lista as roles administrativas disponíveis (rótulo, descrição e permissões),
/// para o form de criação/edição e para o frontend espelhar a UI. A autorização
/// real continua no backend (<see cref="RolePermissions"/>).
/// </summary>
public sealed record ListRolesQuery() : IQuery<IReadOnlyList<AdminRoleDto>>;

internal sealed class ListRolesQueryHandler : IQueryHandler<ListRolesQuery, IReadOnlyList<AdminRoleDto>>
{
    public Task<IReadOnlyList<AdminRoleDto>> HandleAsync(
        ListRolesQuery query,
        CancellationToken cancellationToken)
    {
        var roles = Enum.GetValues<AdminRole>()
            .Select(role => new AdminRoleDto(
                role,
                AdminRoleInfo.Label(role),
                AdminRoleInfo.Description(role),
                RolePermissions.For(role).Select(p => p.ToString()).OrderBy(p => p).ToList()))
            .ToList();

        return Task.FromResult<IReadOnlyList<AdminRoleDto>>(roles);
    }
}
