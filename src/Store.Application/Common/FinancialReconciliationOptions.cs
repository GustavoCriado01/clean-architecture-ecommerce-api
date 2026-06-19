namespace Store.Application.Common;

/// <summary>
/// Configuração da Reconciliação Financeira / Fechamento (seção "FinancialReconciliation") — ADR-042.
/// </summary>
public sealed class FinancialReconciliationOptions
{
    public const string SectionName = "FinancialReconciliation";

    /// <summary>Provider padrão usado quando a execução não especifica um.</summary>
    public string DefaultProvider { get; set; } = "Fake";

    /// <summary>
    /// Tolerância (em centavos) para considerar dois valores "iguais" — absorve
    /// arredondamento. Diferença ≤ tolerância NÃO é divergência de valor.
    /// </summary>
    public int AmountToleranceCents { get; set; } = 2;

    /// <summary>Idade mínima (min) de uma pendência para virar divergência (recente ≠ erro).</summary>
    public int PendingGraceMinutes { get; set; } = 60;

    /// <summary>Pagamento interno aprovado ausente no provider acima desta idade vira Critical.</summary>
    public int MissingInProviderCriticalMinutes { get; set; } = 1440; // 24h

    /// <summary>
    /// Persistir também os itens conciliados corretamente (matched)? Default false:
    /// só divergências viram linha; matched entra apenas nos agregados (ADR-042).
    /// </summary>
    public bool PersistMatchedItems { get; set; } = false;

    /// <summary>Tamanho máximo de itens lidos por lado por execução (proteção).</summary>
    public int MaxRecordsPerRun { get; set; } = 5000;

    public DailyJobOptions DailyJob { get; set; } = new();

    /// <summary>Configuração do fake provider (apenas dev/teste).</summary>
    public FakeProviderOptions Fake { get; set; } = new();

    public decimal AmountTolerance => Math.Max(AmountToleranceCents, 0) / 100m;
}

/// <summary>Job recorrente de fechamento (ADR-042) — DESABILITADO por padrão.</summary>
public sealed class DailyJobOptions
{
    public bool Enabled { get; set; } = false;
    public string Cron { get; set; } = "0 4 * * *"; // 04:00 todo dia (fuso aplicado no Worker)
    public string Provider { get; set; } = "Fake";
}

/// <summary>
/// Parâmetros do <c>FakePaymentReconciliationProvider</c> (ADR-042). Deriva o extrato
/// externo dos pagamentos aprovados internos e injeta divergências controláveis p/ teste.
/// </summary>
public sealed class FakeProviderOptions
{
    /// <summary>Percentual de taxa do gateway aplicado ao bruto (ex.: 0.0499 = 4,99%).</summary>
    public decimal FeePercent { get; set; } = 0.0499m;

    /// <summary>Taxa fixa por transação somada à percentual (em unidades de moeda).</summary>
    public decimal FixedFee { get; set; } = 0m;

    /// <summary>Cenário de divergência simulada (apenas teste): None|MissingInProvider|AmountMismatch|Chargeback|Refund.</summary>
    public string Scenario { get; set; } = "None";
}
