namespace Store.Application.FeatureFlags;

/// <summary>
/// Chaves estáveis das feature flags (ADR-046). Evita strings soltas espalhadas pelo
/// código. A fonte canônica do catálogo (nome/descrição/categoria/default/criticidade)
/// é <see cref="FeatureFlagCatalog"/>.
/// </summary>
public static class FeatureFlagKeys
{
    public static class Payments
    {
        public const string Enabled = "Payments.Enabled";
        public const string FastCheckoutEnabled = "Payments.FastCheckoutEnabled";
        public const string RefundsEnabled = "Payments.RefundsEnabled";
    }

    public static class Shipping
    {
        public const string QuoteProviderEnabled = "Shipping.QuoteProviderEnabled";
        public const string FallbackEstimatedQuoteEnabled = "Shipping.FallbackEstimatedQuoteEnabled";
        public const string ShipmentCreationEnabled = "Shipping.ShipmentCreationEnabled";
        public const string AutomaticShipmentCreationEnabled = "Shipping.AutomaticShipmentCreationEnabled";

        /// <summary>
        /// Kill switch da integração Melhor Envio (ADR-054). Ligada = Melhor Envio é o
        /// provider de cotação/envio. Desligar degrada para o cálculo interno
        /// (<c>ConfigurableShippingService</c>/<c>FakeShippingProvider</c>) sem quebrar o checkout.
        /// </summary>
        public const string MelhorEnvioEnabled = "Shipping.MelhorEnvioEnabled";
    }

    public static class Emails
    {
        public const string Enabled = "Emails.Enabled";
        public const string TransactionalEnabled = "Emails.TransactionalEnabled";
        public const string AbandonedCartEnabled = "Emails.AbandonedCartEnabled";
        public const string AutomaticSendingEnabled = "Emails.AutomaticSendingEnabled";
    }

    public static class Jobs
    {
        public const string AbandonedCartRecoveryEnabled = "Jobs.AbandonedCartRecoveryEnabled";
        public const string ConsistencyCheckEnabled = "Jobs.ConsistencyCheckEnabled";
        public const string OperationalAlertsDetectionEnabled = "Jobs.OperationalAlertsDetectionEnabled";
        public const string FinancialReconciliationDailyEnabled = "Jobs.FinancialReconciliationDailyEnabled";
        public const string IdempotencyCleanupEnabled = "Jobs.IdempotencyCleanupEnabled";
    }

    public static class Store
    {
        public const string CheckoutEnabled = "Store.CheckoutEnabled";
        public const string CartEnabled = "Store.CartEnabled";
        public const string MaintenanceModeEnabled = "Store.MaintenanceModeEnabled";
    }
}
