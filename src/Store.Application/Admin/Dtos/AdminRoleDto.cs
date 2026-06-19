using Store.Domain.Admin;

namespace Store.Application.Admin.Dtos;

/// <summary>
/// Descreve uma role disponível para seleção no Admin (form de usuário) e para o
/// frontend espelhar permissões na UI. A decisão de acesso continua no backend.
/// </summary>
public sealed record AdminRoleDto(
    AdminRole Value,
    string Label,
    string Description,
    IReadOnlyList<string> Permissions);
