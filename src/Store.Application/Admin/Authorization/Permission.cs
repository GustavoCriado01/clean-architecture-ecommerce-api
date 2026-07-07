namespace Store.Application.Admin.Authorization;

/// <summary>
/// Permissões granulares por recurso do painel administrativo. São o "vocabulário"
/// da autorização: controllers exigem permissões (não roles fixas), e cada
/// <see cref="Store.Domain.Admin.AdminRole"/> mapeia para um conjunto delas
/// (<see cref="RolePermissions"/>). Isso mantém a autorização como fonte única
/// no backend e abre espaço para permissões customizadas no futuro sem reescrever
/// endpoints.
///
/// Convenção: <c>View*</c> = leitura/consulta; <c>Manage*</c> = criação/edição/ações.
/// </summary>
public enum Permission
{
    ViewDashboard = 1,

    ViewCategories = 10,
    ManageCategories = 11,
    DeleteCategories = 12,

    ViewProducts = 20,
    ManageProducts = 21,
    /// <summary>
    /// Delete lógico / restauração (ADR-038). Permissões dedicadas e separadas de
    /// <c>Manage*</c>: como o Administrator herda toda permissão nova
    /// automaticamente e nenhum outro role as lista, somente o Administrator pode
    /// deletar/restaurar produto, categoria, cliente e cupom.
    /// </summary>
    DeleteProducts = 22,

    ViewInventory = 30,
    ManageInventory = 31,

    ViewCustomers = 40,
    ManageCustomers = 41,
    DeleteCustomers = 42,

    ViewOrders = 50,
    ManageOrders = 51,
    ManageOrderFulfillment = 52,

    ViewPayments = 60,
    ManagePayments = 61,

    ViewCoupons = 70,
    ManageCoupons = 71,
    DeleteCoupons = 72,

    ViewInvoices = 80,
    ManageInvoices = 81,

    ManageSettings = 90,
    ManageEmailTemplates = 91,

    ManageAdminUsers = 100,

    /// <summary>
    /// Acesso à trilha de auditoria administrativa (somente leitura). Concedida
    /// APENAS ao Auditor — nem o Administrator a possui por padrão (segregação
    /// de funções). Ver ADR-031.
    /// </summary>
    ViewAuditLog = 110,

    /// <summary>
    /// Acesso à fila de problemas operacionais (ADR-034): consulta e ações de
    /// resolução/ignore/retry. <c>View</c> lê; <c>Manage</c> age.
    /// </summary>
    ViewOperationalIssues = 120,
    ManageOperationalIssues = 121,

    /// <summary>
    /// Central de Alertas Operacionais (ADR-041). <c>View</c> é concedida amplamente
    /// (operação enxerga o que precisa de atenção); <c>Manage</c> (acknowledge/
    /// resolve/ignore) é exclusiva do Administrator na v1.
    /// </summary>
    ViewOperationalAlerts = 130,
    ManageOperationalAlerts = 131,

    /// <summary>
    /// Reconciliação Financeira / Fechamento (ADR-042). <c>View</c> lê execuções e
    /// divergências; <c>Manage</c> executa a reconciliação e revisa/ignora/resolve
    /// divergências. Concedidas a Administrator e Financeiro — Auditor NÃO tem acesso
    /// (segregação: dados financeiros sensíveis ficam fora da trilha de auditoria).
    /// </summary>
    ViewFinancialReconciliation = 140,
    ManageFinancialReconciliation = 141,

    /// <summary>
    /// Privacidade / LGPD (ADR-045). <c>View</c> lê as solicitações; <c>Manage</c>
    /// aprova/rejeita (dispara anonimização). <c>Manage</c> é exclusiva do
    /// Administrator; <c>View</c> também é concedida ao Auditor (visibilidade sem ação).
    /// </summary>
    ViewDataPrivacy = 150,
    ManageDataPrivacy = 151,

    /// <summary>
    /// Feature Flags / Kill Switch (ADR-046). <c>View</c> lê os controles operacionais;
    /// <c>Manage</c> liga/desliga. Ambas restritas ao Administrator na v1.
    /// </summary>
    ViewFeatureFlags = 160,
    ManageFeatureFlags = 161,

    /// <summary>
    /// Exportação de dados (ADR-047). Permissões DEDICADAS (export tem risco maior que ver,
    /// por LGPD/vazamento). Administrator tem todas; roles de domínio só a sua; Auditor não exporta.
    /// </summary>
    ExportOrders = 170,
    ExportCustomers = 171,
    ExportProducts = 172,

    /// <summary>
    /// Promoções / conteúdo da vitrine (ADR-050): banners (hero/faixas/modal) e
    /// curadoria das seções da home. <c>View</c> lê; <c>Manage</c> cria/edita/exclui.
    /// Concedidas ao Administrator (herança automática); demais roles não gerenciam vitrine na v1.
    /// </summary>
    ViewPromotions = 180,
    ManagePromotions = 181,

    /// <summary>
    /// SEO / metadados das páginas (ADR-051): título, descrição e imagem Open Graph
    /// editáveis pelo admin. Só Administrator na v1.
    /// </summary>
    ManageSeo = 190,

    /// <summary>
    /// Avaliações de produto (ADR-053). <c>View</c> lê a fila/ranking; <c>Manage</c>
    /// responde/exclui/reage (amei/resolvido). Concedidas ao Administrator e ao Support
    /// (atendimento modera avaliações).
    /// </summary>
    ViewReviews = 200,
    ManageReviews = 201,

    /// <summary>
    /// Integrações externas (ADR-054): Melhor Envio etc. <c>View</c> lê o status da
    /// conexão; <c>Manage</c> autoriza/desconecta. Só Administrator na v1 (herança automática).
    /// </summary>
    ViewIntegrations = 210,
    ManageIntegrations = 211
}
