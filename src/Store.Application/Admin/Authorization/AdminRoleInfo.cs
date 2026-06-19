using Store.Domain.Admin;

namespace Store.Application.Admin.Authorization;

/// <summary>
/// Rótulos e descrições (pt-BR) de cada <see cref="AdminRole"/>. Fonte única
/// usada pela listagem de roles e pelos DTOs de usuário admin — evita espalhar
/// strings de exibição pelos handlers.
/// </summary>
public static class AdminRoleInfo
{
    public static string Label(AdminRole role) => role switch
    {
        AdminRole.Administrator => "Administrador",
        AdminRole.Support => "Suporte",
        AdminRole.Finance => "Financeiro",
        AdminRole.Logistics => "Operador de Logística",
        AdminRole.Auditor => "Auditor",
        _ => role.ToString(),
    };

    public static string Description(AdminRole role) => role switch
    {
        AdminRole.Administrator => "Acesso total ao painel, incluindo gestão de usuários administrativos e configurações.",
        AdminRole.Support => "Atendimento ao cliente: clientes, pedidos e rastreio; consulta de pagamentos e notas.",
        AdminRole.Finance => "Financeiro: pagamentos, reembolsos e notas fiscais; consulta de pedidos e clientes.",
        AdminRole.Logistics => "Logística: estoque, movimentações e envio; consulta de catálogo e pedidos.",
        AdminRole.Auditor => "Auditoria: acesso exclusivo à trilha de auditoria administrativa (somente leitura).",
        _ => string.Empty,
    };
}
