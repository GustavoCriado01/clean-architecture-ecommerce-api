using Store.Application.Common;
using Store.Domain.Finance;
using Store.Domain.Payments;

namespace Store.Application.Abstractions.Persistence;

/// <summary>
/// Persistência da reconciliação financeira (ADR-042): execuções (<see cref="FinancialReconciliationRun"/>)
/// e seus itens divergentes, além da leitura da FONTE INTERNA (pagamentos do período).
/// </summary>
public interface IFinancialReconciliationRepository
{
    void AddRun(FinancialReconciliationRun run);
    void UpdateRun(FinancialReconciliationRun run);
    void UpdateItem(FinancialReconciliationItem item);

    Task<FinancialReconciliationRun?> GetRunByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<FinancialReconciliationItem?> GetItemByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<PagedResult<FinancialReconciliationRun>> SearchRunsAsync(
        FinancialReconciliationRunFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken);

    Task<PagedResult<FinancialReconciliationItem>> SearchItemsAsync(
        FinancialReconciliationItemFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken);

    /// <summary>
    /// Existe execução para o mesmo provider cujo período se sobrepõe ao informado?
    /// Usado pela idempotência do job diário (não refaz o fechamento do mesmo dia).
    /// </summary>
    Task<bool> ExistsRunForPeriodAsync(
        string provider, DateTime periodStart, DateTime periodEnd, CancellationToken cancellationToken);

    /// <summary>
    /// FONTE INTERNA: pagamentos do período (anchor em <c>Payment.CreatedAt</c>) com o
    /// número do pedido, para o motor de reconciliação comparar com o extrato externo.
    /// </summary>
    Task<IReadOnlyList<InternalPaymentReconciliationRecord>> GetInternalPaymentsAsync(
        DateTime periodStart, DateTime periodEnd, int max, CancellationToken cancellationToken);
}

/// <summary>Projeção de um pagamento interno para reconciliação (ADR-042).</summary>
public sealed record InternalPaymentReconciliationRecord(
    Guid PaymentId,
    Guid OrderId,
    string OrderNumber,
    string? ExternalPaymentId,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    string Method,
    DateTime CreatedAt,
    DateTime? ProcessedAt);
