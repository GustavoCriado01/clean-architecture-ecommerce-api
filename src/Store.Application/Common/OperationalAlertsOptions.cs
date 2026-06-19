namespace Store.Application.Common;

/// <summary>
/// Configuração da Central de Alertas Operacionais (seção "OperationalAlerts") — ADR-041.
/// </summary>
public sealed class OperationalAlertsOptions
{
    public const string SectionName = "OperationalAlerts";

    public bool Enabled { get; set; } = true;
    public string DetectionJobCron { get; set; } = "*/15 * * * *";

    /// <summary>Falhas seguidas de um job crítico para virar alerta Critical.</summary>
    public int JobFailureThreshold { get; set; } = 3;

    /// <summary>Falhas de integração na janela para virar alerta.</summary>
    public int IntegrationFailureThreshold { get; set; } = 3;
    public int IntegrationFailureWindowMinutes { get; set; } = 15;

    /// <summary>Janela (min) para reabrir um alerta resolvido em vez de criar um novo.</summary>
    public int ReopenCooldownMinutes { get; set; } = 120;

    /// <summary>Estoque &lt;= este valor gera LowStock; 0 gera OutOfStock.</summary>
    public int LowStockThreshold { get; set; } = 5;

    /// <summary>Falhas de e-mail crítico para virar alerta.</summary>
    public int EmailFailureThreshold { get; set; } = 3;

    public OrderStuckThresholds OrderStuck { get; set; } = new();

    public TimeSpan ReopenCooldown => TimeSpan.FromMinutes(ReopenCooldownMinutes <= 0 ? 120 : ReopenCooldownMinutes);
}

public sealed class OrderStuckThresholds
{
    public int AwaitingPaymentMinutes { get; set; } = 60;
    public int PaidWithoutShipmentMinutes { get; set; } = 30;
    public int ProcessingHours { get; set; } = 24;
    public int RequiresManualReviewMinutes { get; set; } = 60;
    public int RefundPendingMinutes { get; set; } = 120;
    public int PaymentReconciliationMinutes { get; set; } = 60;
    public int ShipmentCreationFailedMinutes { get; set; } = 30;
}
