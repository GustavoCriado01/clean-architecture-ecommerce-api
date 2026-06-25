using Store.Application.Admin.Authorization;
using Store.Domain.Admin;

namespace Store.Application.Admin.Dtos;

/// <summary>
/// Identidade do admin autenticado — usada por login e por "me". O API mint o JWT
/// a partir daqui. <see cref="MustChangePassword"/> dirige o fluxo de troca
/// obrigatória no primeiro acesso. Sem material de senha.
/// </summary>
public sealed record AuthenticatedAdminDto(
    Guid Id,
    string Name,
    string Email,
    AdminRole Role,
    string RoleLabel,
    bool MustChangePassword,
    bool TwoFactorEnabled)
{
    public static AuthenticatedAdminDto From(AdminUser admin) => new(
        admin.Id,
        admin.Name,
        admin.Email.Value,
        admin.Role,
        AdminRoleInfo.Label(admin.Role),
        admin.MustChangePassword,
        admin.TwoFactorEnabled);
}
