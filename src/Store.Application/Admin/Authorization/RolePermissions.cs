using Store.Domain.Admin;

namespace Store.Application.Admin.Authorization;

/// <summary>
/// Matriz RBAC: mapeia cada <see cref="AdminRole"/> ao seu conjunto de
/// <see cref="Permission"/>. FONTE ÚNICA da autorização — o frontend apenas
/// espelha este mapa para esconder menu/botões; a decisão real é sempre aqui.
///
/// Administrator recebe TODAS as permissões automaticamente, EXCETO
/// <see cref="Permission.ViewAuditLog"/> — a trilha de auditoria é exclusiva do
/// Auditor (segregação de funções; nem o super-admin a vê por padrão). Ver ADR-031.
/// </summary>
public static class RolePermissions
{
    // Permissões que o Administrator NÃO herda automaticamente (segregação de funções).
    private static readonly IReadOnlySet<Permission> AdministratorExclusions =
        new HashSet<Permission> { Permission.ViewAuditLog };

    private static readonly IReadOnlySet<Permission> AllForAdministrator =
        Enum.GetValues<Permission>().Where(p => !AdministratorExclusions.Contains(p)).ToHashSet();

    private static readonly IReadOnlyDictionary<AdminRole, IReadOnlySet<Permission>> Map =
        new Dictionary<AdminRole, IReadOnlySet<Permission>>
        {
            [AdminRole.Administrator] = AllForAdministrator,

            // Atendimento ao cliente: clientes (CRUD), pedidos/rastreio (leitura),
            // pagamentos e notas (consulta).
            [AdminRole.Support] = new HashSet<Permission>
            {
                Permission.ViewDashboard,
                Permission.ViewCustomers,
                Permission.ManageCustomers,
                Permission.ViewOrders,
                Permission.ViewPayments,
                Permission.ViewInvoices,
                // Central de alertas em leitura (ADR-041).
                Permission.ViewOperationalAlerts,
                // Exportação de clientes e pedidos (ADR-047).
                Permission.ExportCustomers,
                Permission.ExportOrders,
                // Moderação de avaliações (ADR-053).
                Permission.ViewReviews,
                Permission.ManageReviews,
            },

            // Financeiro: pagamentos (ações), notas (ações), pedidos/clientes/cupons
            // em consulta.
            [AdminRole.Finance] = new HashSet<Permission>
            {
                Permission.ViewDashboard,
                Permission.ViewOrders,
                Permission.ViewPayments,
                Permission.ManagePayments,
                Permission.ViewInvoices,
                Permission.ManageInvoices,
                Permission.ViewCustomers,
                Permission.ViewCoupons,
                // Financeiro resolve issues de pagamento/estorno (ADR-034).
                Permission.ViewOperationalIssues,
                Permission.ManageOperationalIssues,
                // Central de alertas em leitura (ADR-041).
                Permission.ViewOperationalAlerts,
                // Reconciliação financeira / fechamento (ADR-042): leitura + ações.
                Permission.ViewFinancialReconciliation,
                Permission.ManageFinancialReconciliation,
                // Exportação de pedidos (ADR-047) — análise financeira.
                Permission.ExportOrders,
            },

            // Logística: estoque/movimentações (ações), envio (status), catálogo e
            // notas em consulta.
            [AdminRole.Logistics] = new HashSet<Permission>
            {
                Permission.ViewDashboard,
                Permission.ViewOrders,
                Permission.ManageOrderFulfillment,
                Permission.ViewProducts,
                Permission.ViewCategories,
                Permission.ViewInventory,
                Permission.ManageInventory,
                Permission.ViewInvoices,
                // Logística resolve issues de frete (ADR-035).
                Permission.ViewOperationalIssues,
                Permission.ManageOperationalIssues,
                // Central de alertas em leitura (ADR-041).
                Permission.ViewOperationalAlerts,
                // Exportação de produtos e pedidos (ADR-047).
                Permission.ExportProducts,
                Permission.ExportOrders,
            },

            // Auditor: trilha de auditoria (somente leitura) + visibilidade das
            // solicitações LGPD (ADR-045) e dos controles operacionais (ADR-046) — sem
            // ações. Segregação de funções.
            [AdminRole.Auditor] = new HashSet<Permission>
            {
                Permission.ViewAuditLog,
                Permission.ViewDataPrivacy,
                Permission.ViewFeatureFlags,
            },
        };

    public static IReadOnlySet<Permission> For(AdminRole role) =>
        Map.TryGetValue(role, out var perms) ? perms : EmptySet;

    public static bool Has(AdminRole role, Permission permission) =>
        For(role).Contains(permission);

    private static readonly IReadOnlySet<Permission> EmptySet = new HashSet<Permission>();
}
