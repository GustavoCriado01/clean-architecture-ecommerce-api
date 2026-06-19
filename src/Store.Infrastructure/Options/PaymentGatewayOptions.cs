namespace Store.Infrastructure.Options;

public enum FakePaymentMode
{
    AlwaysApprove,
    AlwaysRefuse,
    Random,
    /// <summary>Simula falha transitória/timeout na cobrança (ADR-039) — força reconciliação.</summary>
    Transient,
}

public enum FakeRefundMode
{
    AlwaysSucceed,
    AlwaysFail,
    Random,
    /// <summary>Simula falha transitória/timeout no estorno (ADR-039) — mantém RefundPending.</summary>
    Transient,
}

/// <summary>Desfecho simulado da consulta de reconciliação ao provider (ADR-039).</summary>
public enum FakeReconcileStatus
{
    Pending,
    Approved,
    Refused,
}

public sealed class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";

    public FakePaymentMode Mode { get; set; } = FakePaymentMode.AlwaysApprove;

    /// <summary>Modo do estorno fake (ADR-034). Permite testar RefundFailed.</summary>
    public FakeRefundMode RefundMode { get; set; } = FakeRefundMode.AlwaysSucceed;

    /// <summary>Desfecho simulado da consulta de reconciliação de cobrança (ADR-039).</summary>
    public FakeReconcileStatus ReconcileStatus { get; set; } = FakeReconcileStatus.Pending;
}
