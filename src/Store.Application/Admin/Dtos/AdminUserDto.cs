using Store.Application.Admin.Authorization;
using Store.Domain.Admin;

namespace Store.Application.Admin.Dtos;

/// <summary>
/// Projeção de um usuário admin para a UI. NUNCA carrega <c>PasswordHash</c>.
/// </summary>
public sealed record AdminUserDto(
    Guid Id,
    string Name,
    string Email,
    AdminRole Role,
    string RoleLabel,
    bool IsActive,
    bool MustChangePassword,
    DateTime CreatedAt,
    DateTime? LastLoginAt)
{
    public static AdminUserDto From(AdminUser admin) => new(
        admin.Id,
        admin.Name,
        admin.Email.Value,
        admin.Role,
        AdminRoleInfo.Label(admin.Role),
        admin.IsActive,
        admin.MustChangePassword,
        admin.CreatedAt,
        admin.LastLoginAt);
}

/// <summary>
/// Retorno da criação de um admin: os dados do usuário + a senha temporária
/// exibida UMA ÚNICA VEZ (o backend nunca mais a expõe).
/// </summary>
public sealed record AdminUserCreatedDto(AdminUserDto User, string TemporaryPassword);

/// <summary>Retorno do reset de senha: senha temporária exibida uma única vez.</summary>
public sealed record AdminPasswordResetDto(Guid Id, string TemporaryPassword);
