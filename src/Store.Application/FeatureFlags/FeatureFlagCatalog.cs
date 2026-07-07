using Store.Domain.Configuration;

namespace Store.Application.FeatureFlags;

/// <summary>Definição de catálogo de uma flag conhecida (ADR-046).</summary>
public sealed record FeatureFlagDefinition(
    string Key,
    string Name,
    string Description,
    FeatureFlagCategory Category,
    bool DefaultValue,
    bool IsCritical,
    bool RequiresReasonToChange,
    bool IsPublic);

/// <summary>
/// Catálogo canônico das feature flags da v1 (ADR-046). Fonte da verdade para
/// nome/descrição/categoria/default/criticidade e para o seed. O <c>DefaultValue</c>
/// espelha o comportamento atual do appsettings (bootstrap); o valor operacional vive
/// no banco. <c>IsPublic</c> marca o que pode ser exposto à Store (sem flags internas).
///
/// "DefaultValue = true" para um kill switch significa OPERAÇÃO NORMAL (ligado). A
/// exceção é <c>Store.MaintenanceModeEnabled</c>, cujo "true" significa manutenção ativa.
/// </summary>
public static class FeatureFlagCatalog
{
    public static readonly IReadOnlyList<FeatureFlagDefinition> All = new List<FeatureFlagDefinition>
    {
        // ---- Pagamento ----
        new(FeatureFlagKeys.Payments.Enabled, "Pagamentos habilitados",
            "Permite iniciar pagamentos no checkout. Desligar bloqueia novos pagamentos.",
            FeatureFlagCategory.Payments, DefaultValue: true, IsCritical: true, RequiresReasonToChange: true, IsPublic: true),
        new(FeatureFlagKeys.Payments.FastCheckoutEnabled, "Pagamento rápido",
            "Kill switch da etapa de pagamento do checkout. Desligar impede finalizar o pagamento.",
            FeatureFlagCategory.Payments, DefaultValue: true, IsCritical: true, RequiresReasonToChange: true, IsPublic: true),
        new(FeatureFlagKeys.Payments.RefundsEnabled, "Estornos habilitados",
            "Permite iniciar estornos. (Preparada — integração futura.)",
            FeatureFlagCategory.Payments, DefaultValue: true, IsCritical: true, RequiresReasonToChange: true, IsPublic: false),

        // ---- Frete / Logística ----
        new(FeatureFlagKeys.Shipping.QuoteProviderEnabled, "Cotação de frete (provider)",
            "Chama o provider externo de cotação de frete. Desligar usa fallback estimado (se permitido) ou bloqueia a cotação.",
            FeatureFlagCategory.Shipping, DefaultValue: true, IsCritical: true, RequiresReasonToChange: true, IsPublic: true),
        new(FeatureFlagKeys.Shipping.FallbackEstimatedQuoteEnabled, "Frete estimado (fallback)",
            "Permite usar um frete estimado quando a cotação do provider está indisponível/desligada.",
            FeatureFlagCategory.Shipping, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: true),
        new(FeatureFlagKeys.Shipping.AutomaticShipmentCreationEnabled, "Criação automática de envio",
            "Cria o envio automaticamente quando o pagamento é aprovado. Desligar deixa o pedido aguardando ação manual.",
            FeatureFlagCategory.Shipping, DefaultValue: true, IsCritical: true, RequiresReasonToChange: true, IsPublic: false),
        new(FeatureFlagKeys.Shipping.ShipmentCreationEnabled, "Criação de envio (provider)",
            "Permite criar o envio no provider externo. Desligar pausa qualquer criação de envio. (Preparada.)",
            FeatureFlagCategory.Shipping, DefaultValue: true, IsCritical: true, RequiresReasonToChange: true, IsPublic: false),
        new(FeatureFlagKeys.Shipping.MelhorEnvioEnabled, "Integração Melhor Envio",
            "Usa o Melhor Envio como provider de cotação. Desligar degrada para o cálculo interno sem quebrar o checkout (ADR-054).",
            FeatureFlagCategory.Shipping, DefaultValue: true, IsCritical: true, RequiresReasonToChange: true, IsPublic: false),

        // ---- E-mails ----
        new(FeatureFlagKeys.Emails.Enabled, "E-mails habilitados",
            "Chave mestra de envio de e-mails. (Preparada — integração futura.)",
            FeatureFlagCategory.Emails, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: false),
        new(FeatureFlagKeys.Emails.TransactionalEnabled, "E-mails transacionais",
            "E-mails de pedido/conta. (Preparada — integração futura.)",
            FeatureFlagCategory.Emails, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: false),
        new(FeatureFlagKeys.Emails.AbandonedCartEnabled, "E-mail de carrinho abandonado",
            "Envio de recuperação de carrinho. (Preparada — integração futura.)",
            FeatureFlagCategory.Emails, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: false),
        new(FeatureFlagKeys.Emails.AutomaticSendingEnabled, "Envio automático de e-mails",
            "Envios automáticos (jobs/handlers). (Preparada — integração futura.)",
            FeatureFlagCategory.Emails, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: false),

        // ---- Jobs (default espelha o appsettings atual) ----
        new(FeatureFlagKeys.Jobs.AbandonedCartRecoveryEnabled, "Job: recuperação de carrinho",
            "Job de recuperação de carrinho abandonado. (Preparada — integração futura.)",
            FeatureFlagCategory.Jobs, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: false),
        new(FeatureFlagKeys.Jobs.ConsistencyCheckEnabled, "Job: consistência diária",
            "Job diário de consistência (ADR-043). (Preparada — integração futura.)",
            FeatureFlagCategory.Jobs, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: false),
        new(FeatureFlagKeys.Jobs.OperationalAlertsDetectionEnabled, "Job: detecção de alertas",
            "Job de detecção de alertas operacionais (ADR-041). (Preparada — integração futura.)",
            FeatureFlagCategory.Jobs, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: false),
        new(FeatureFlagKeys.Jobs.FinancialReconciliationDailyEnabled, "Job: reconciliação financeira diária",
            "Job diário de reconciliação financeira (ADR-042). Default desligado. (Preparada.)",
            FeatureFlagCategory.Jobs, DefaultValue: false, IsCritical: false, RequiresReasonToChange: false, IsPublic: false),
        new(FeatureFlagKeys.Jobs.IdempotencyCleanupEnabled, "Job: limpeza de idempotência",
            "Job de limpeza de registros de idempotência. (Preparada.)",
            FeatureFlagCategory.Jobs, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: false),

        // ---- Loja / Checkout ----
        new(FeatureFlagKeys.Store.CheckoutEnabled, "Checkout habilitado",
            "Permite finalizar pedidos. Desligar bloqueia o checkout. (Preparada.)",
            FeatureFlagCategory.Store, DefaultValue: true, IsCritical: true, RequiresReasonToChange: true, IsPublic: true),
        new(FeatureFlagKeys.Store.CartEnabled, "Carrinho habilitado",
            "Permite usar o carrinho. (Preparada.)",
            FeatureFlagCategory.Store, DefaultValue: true, IsCritical: false, RequiresReasonToChange: false, IsPublic: true),
        new(FeatureFlagKeys.Store.MaintenanceModeEnabled, "Modo manutenção",
            "Quando LIGADA, coloca a loja em manutenção parcial. (Preparada.)",
            FeatureFlagCategory.Store, DefaultValue: false, IsCritical: true, RequiresReasonToChange: true, IsPublic: true),
    };

    private static readonly IReadOnlyDictionary<string, FeatureFlagDefinition> ByKey =
        All.ToDictionary(d => d.Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Flags que existem no catálogo mas AINDA NÃO têm efeito real na v1 (ADR-048).
    /// São exibidas no Admin como "Planejada/Futuro" (toggle desabilitado) e o backend
    /// rejeita alterá-las — para nunca vender um botão que aparenta desligar algo sem
    /// fazer nada. Quando uma destas for cabeada de verdade, basta removê-la daqui.
    /// </summary>
    public static readonly IReadOnlySet<string> NotYetEffective = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        FeatureFlagKeys.Payments.RefundsEnabled,
        FeatureFlagKeys.Shipping.ShipmentCreationEnabled,
        FeatureFlagKeys.Emails.Enabled,
        FeatureFlagKeys.Emails.TransactionalEnabled,
        FeatureFlagKeys.Emails.AbandonedCartEnabled,
        FeatureFlagKeys.Emails.AutomaticSendingEnabled,
    };

    /// <summary>True quando a flag tem efeito real nesta versão (ADR-048).</summary>
    public static bool IsImplemented(string key) => !NotYetEffective.Contains(key);

    public static FeatureFlagDefinition? Find(string key) =>
        ByKey.TryGetValue(key, out var def) ? def : null;

    /// <summary>Default seguro (catálogo) quando a flag não está no banco ou o banco falha.</summary>
    public static bool DefaultFor(string key) => Find(key)?.DefaultValue ?? true;
}
