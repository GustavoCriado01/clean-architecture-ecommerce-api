using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Payments;

public sealed class Payment : AggregateRoot
{
    private static readonly IReadOnlyDictionary<PaymentStatus, PaymentStatus[]> AllowedTransitions =
        new Dictionary<PaymentStatus, PaymentStatus[]>
        {
            // ADR-034 — Pending também pode virar LateApproved (aprovação tardia,
            // quando o pedido já não está elegível). Approved/LateApproved seguem
            // para o estorno (direto ou via RefundPending) ou revisão manual.
            [PaymentStatus.Pending] = new[]
            {
                PaymentStatus.Approved, PaymentStatus.Refused, PaymentStatus.Canceled, PaymentStatus.LateApproved,
            },
            [PaymentStatus.Approved] = new[]
            {
                PaymentStatus.Refunded, PaymentStatus.RefundPending, PaymentStatus.RequiresManualReview,
            },
            [PaymentStatus.LateApproved] = new[]
            {
                PaymentStatus.Refunded, PaymentStatus.RefundPending, PaymentStatus.RequiresManualReview,
            },
            // Estorno assíncrono/resiliente: tenta (RefundPending), confirma (Refunded)
            // ou falha (RefundFailed). RefundFailed pode ser re-tentado ou revisado.
            [PaymentStatus.RefundPending] = new[] { PaymentStatus.Refunded, PaymentStatus.RefundFailed },
            [PaymentStatus.RefundFailed] = new[]
            {
                PaymentStatus.RefundPending, PaymentStatus.Refunded, PaymentStatus.RequiresManualReview,
            },
            [PaymentStatus.RequiresManualReview] = new[]
            {
                PaymentStatus.Refunded, PaymentStatus.RefundPending, PaymentStatus.Canceled,
            },
            [PaymentStatus.Refused] = Array.Empty<PaymentStatus>(),
            [PaymentStatus.Canceled] = Array.Empty<PaymentStatus>(),
            [PaymentStatus.Refunded] = Array.Empty<PaymentStatus>(),
        };

    public Guid OrderId { get; private set; }
    public Money Amount { get; private set; } = null!;
    public string Method { get; private set; } = null!;
    public PaymentStatus Status { get; private set; }
    public string? RefusalReason { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }

    // RESILIÊNCIA OPERACIONAL (ADR-034).
    /// <summary>Identificador da transação no provider externo (idempotência/reconciliação).</summary>
    public string? ExternalPaymentId { get; private set; }
    /// <summary>Motivo da última falha de estorno (provider). Null quando não houve falha.</summary>
    public string? RefundFailureReason { get; private set; }

    // RECONCILIAÇÃO (ADR-039). Quando a cobrança fica INCERTA (timeout/erro transitório
    // após o esgotamento do retry), NÃO marcamos aprovado nem recusado: o pagamento
    // permanece Pending e é sinalizado para reconciliação — um job consulta o provider
    // depois e decide. Evita cobrança dupla e aprovação/recusa falsa.
    public bool RequiresReconciliation { get; private set; }
    public string? ReconciliationReason { get; private set; }
    public DateTime? ReconciliationRequestedAt { get; private set; }

    // SNAPSHOT HISTÓRICO (ADR-037). Exibição do pagamento no histórico do pedido.
    // NUNCA armazenar PAN/CVV/token sensível — só dado seguro (brand/last4).
    public string? Provider { get; private set; }
    public int? Installments { get; private set; }
    public string? CardBrand { get; private set; }
    public string? CardLast4 { get; private set; }

    private Payment() { }

    public Payment(Guid orderId, Money amount, string method, DateTime? now = null)
    {
        if (orderId == Guid.Empty) throw new DomainException("Pedido é obrigatório.");
        if (amount is null) throw new DomainException("Valor é obrigatório.");
        if (amount.IsNegative || amount.IsZero)
            throw new DomainException("Valor do pagamento deve ser maior que zero.");
        if (string.IsNullOrWhiteSpace(method))
            throw new DomainException("Método de pagamento é obrigatório.");

        OrderId = orderId;
        Amount = amount;
        Method = method.Trim();
        Status = PaymentStatus.Pending;
        CreatedAt = now ?? DateTime.UtcNow;
    }

    public void Approve(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.Approved);
        ClearReconciliation();
        ProcessedAt = now ?? DateTime.UtcNow;
        Raise(new PaymentApprovedDomainEvent(Id, OrderId));
    }

    /// <summary>
    /// Aprovação TARDIA (ADR-034): o gateway aprovou, mas o pedido já não está
    /// elegível (cancelado/expirado/reserva liberada). NÃO dispara
    /// <see cref="PaymentApprovedDomainEvent"/> — não há consumo de estoque nem
    /// e-mail de confirmação. A inconsistência é tratada pela camada de resiliência.
    /// </summary>
    public void ApproveLate(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.LateApproved);
        ClearReconciliation();
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    public void Refuse(string reason, DateTime? now = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Motivo da recusa é obrigatório.");
        TransitionTo(PaymentStatus.Refused);
        ClearReconciliation();
        RefusalReason = reason.Trim();
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    public void Cancel(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.Canceled);
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    /// <summary>
    /// Estorno IMEDIATO bem-sucedido (Approved/LateApproved → Refunded). Usado quando
    /// o provider confirma o estorno de forma síncrona. Para estorno em duas fases
    /// (provider assíncrono ou com possibilidade de falha) use
    /// <see cref="BeginRefund"/> + <see cref="ConfirmRefund"/>/<see cref="FailRefund"/>.
    /// </summary>
    public void Refund(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.Refunded);
        RefundFailureReason = null;
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    /// <summary>Inicia um estorno (→ RefundPending). O resultado é confirmado depois.</summary>
    public void BeginRefund(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.RefundPending);
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    /// <summary>Confirma um estorno em andamento (RefundPending/RefundFailed → Refunded).</summary>
    public void ConfirmRefund(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.Refunded);
        RefundFailureReason = null;
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    /// <summary>Registra a falha de um estorno (RefundPending → RefundFailed).</summary>
    public void FailRefund(string reason, DateTime? now = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Motivo da falha de estorno é obrigatório.");
        TransitionTo(PaymentStatus.RefundFailed);
        RefundFailureReason = reason.Trim();
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    /// <summary>Coloca o pagamento em revisão manual (ADR-034).</summary>
    public void FlagForManualReview(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.RequiresManualReview);
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    /// <summary>
    /// Sinaliza que a cobrança ficou INCERTA (timeout/erro transitório) e precisa de
    /// reconciliação com o provider (ADR-039). Só válido em <see cref="PaymentStatus.Pending"/> —
    /// o status NÃO muda (não aprova nem recusa).
    /// </summary>
    public void FlagForReconciliation(string reason, DateTime? now = null)
    {
        if (Status != PaymentStatus.Pending)
            throw new DomainException("Só é possível reconciliar um pagamento pendente.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Motivo da reconciliação é obrigatório.");

        RequiresReconciliation = true;
        ReconciliationReason = reason.Trim();
        ReconciliationRequestedAt = now ?? DateTime.UtcNow;
    }

    /// <summary>Limpa o sinalizador de reconciliação (após o provider confirmar o desfecho).</summary>
    public void ClearReconciliation()
    {
        RequiresReconciliation = false;
        ReconciliationReason = null;
        ReconciliationRequestedAt = null;
    }

    /// <summary>Registra o id externo da transação (idempotência/reconciliação).</summary>
    public void SetExternalPaymentId(string externalPaymentId)
    {
        if (string.IsNullOrWhiteSpace(externalPaymentId))
            throw new DomainException("ExternalPaymentId não pode ser vazio.");
        ExternalPaymentId = externalPaymentId.Trim();
    }

    /// <summary>
    /// Registra o snapshot histórico do pagamento (ADR-037). Apenas dados seguros:
    /// provider, parcelas, bandeira e últimos 4 dígitos. Nunca PAN/CVV/token sensível.
    /// </summary>
    public void SetPaymentSnapshot(string? provider, int? installments, string? cardBrand, string? cardLast4)
    {
        Provider = string.IsNullOrWhiteSpace(provider) ? null : provider.Trim();
        Installments = installments is > 0 ? installments : null;
        CardBrand = string.IsNullOrWhiteSpace(cardBrand) ? null : cardBrand.Trim();
        var digits = cardLast4 is null ? null : new string(cardLast4.Where(char.IsDigit).ToArray());
        CardLast4 = string.IsNullOrWhiteSpace(digits) ? null : digits[^Math.Min(4, digits.Length)..];
    }

    /// <summary>
    /// Indica se o pagamento pode transicionar para <paramref name="next"/> a partir
    /// do status atual, sem lançar exceção (decisão de fluxo na camada de resiliência).
    /// </summary>
    public bool CanTransitionTo(PaymentStatus next) => AllowedTransitions[Status].Contains(next);

    private void TransitionTo(PaymentStatus next)
    {
        if (!AllowedTransitions[Status].Contains(next))
            throw new InvalidPaymentStatusTransitionException(Status, next);
        Status = next;
    }
}
