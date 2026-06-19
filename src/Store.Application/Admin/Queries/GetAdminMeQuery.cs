using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Admin.Dtos;
using Store.Application.Common;
using Store.Domain.Admin;

namespace Store.Application.Admin.Queries;

/// <summary>Dados do admin autenticado (para o frontend hidratar a sessão).</summary>
public sealed record GetAdminMeQuery() : IQuery<AuthenticatedAdminDto>;

internal sealed class GetAdminMeQueryHandler : IQueryHandler<GetAdminMeQuery, AuthenticatedAdminDto>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAdminUserRepository _admins;

    public GetAdminMeQueryHandler(ICurrentUserService currentUser, IAdminUserRepository admins)
    {
        _currentUser = currentUser;
        _admins = admins;
    }

    public async Task<AuthenticatedAdminDto> HandleAsync(
        GetAdminMeQuery query,
        CancellationToken cancellationToken)
    {
        var adminId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Usuário não autenticado.");

        var admin = await _admins.GetByIdAsync(adminId, cancellationToken)
            ?? throw new NotFoundException(nameof(AdminUser), adminId);

        // Conta desativada após a emissão do token não pode mais operar.
        if (!admin.IsActive)
            throw new UnauthorizedAccessException("Usuário administrativo inativo.");

        return AuthenticatedAdminDto.From(admin);
    }
}
