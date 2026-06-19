namespace Store.Application.Common;

/// <summary>
/// Configuração do job diário de consistência (seção "ConsistencyCheck") — ADR-043.
/// Rede de segurança que reexecuta rotinas idempotentes (catch-all) e detecta/escala
/// inconsistências que escaparam dos jobs rápidos de 5–15 min.
/// </summary>
public sealed class ConsistencyCheckOptions
{
    public const string SectionName = "ConsistencyCheck";

    public bool Enabled { get; set; } = true;
    public string Cron { get; set; } = "0 3 * * *";

    public int BatchSize { get; set; } = 200;

    /// <summary>Teto de correções automáticas por execução (proteção operacional).</summary>
    public int MaxAutoFixPerRun { get; set; } = 500;

    /// <summary>Modo simulação: detecta e loga o que faria, sem alterar estado nem criar issue/alerta.</summary>
    public bool DryRun { get; set; }

    // --- Catch-all (reexecuta rotinas rápidas idempotentes) -----------------
    public bool RetryShipmentsInDailyJob { get; set; } = true;
    public bool RetryRefundsInDailyJob { get; set; } = true;
    public bool ReconcilePaymentsInDailyJob { get; set; } = true;

    // --- Limiares de detecção ----------------------------------------------
    /// <summary>Pedido pago sem frete por mais que isto vira issue/alerta.</summary>
    public int PaidWithoutShipmentMinutes { get; set; } = 30;

    /// <summary>Pedido em RequiresManualReview por mais que isto gera alerta de acompanhamento.</summary>
    public int RequiresManualReviewHours { get; set; } = 4;
}
