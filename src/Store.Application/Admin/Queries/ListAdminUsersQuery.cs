using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Admin.Dtos;

namespace Store.Application.Admin.Queries;

/// <summary>Lista todos os usuários admin. Restrito a Administrator pela policy do endpoint.</summary>
public sealed record ListAdminUsersQuery() : IQuery<IReadOnlyList<AdminUserDto>>;

internal sealed class ListAdminUsersQueryHandler
    : IQueryHandler<ListAdminUsersQuery, IReadOnlyList<AdminUserDto>>
{
    private readonly IAdminUserRepository _admins;

    public ListAdminUsersQueryHandler(IAdminUserRepository admins)
    {
        _admins = admins;
    }

    public async Task<IReadOnlyList<AdminUserDto>> HandleAsync(
        ListAdminUsersQuery query,
        CancellationToken cancellationToken)
    {
        var admins = await _admins.ListAsync(cancellationToken);
        return admins.Select(AdminUserDto.From).ToList();
    }
}
