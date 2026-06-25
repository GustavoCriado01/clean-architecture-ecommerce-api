using Store.Application.Common;
using Store.Domain.Invoices;

namespace Store.Application.Abstractions.Persistence;

public interface IOrderInvoiceRepository
{
    Task<OrderInvoice?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Nota fiscal (não excluída) de um pedido, se existir.</summary>
    Task<OrderInvoice?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Indica se o pedido já possui nota fiscal ativa (não excluída).</summary>
    Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Indica se o pedido possui ao menos uma nota fiscal VÁLIDA — ativa
    /// (não excluída) e NÃO cancelada. Usado para permitir a transição para
    /// "Nota Fiscal Emitida" apenas quando há nota fiscal de fato.
    /// </summary>
    Task<bool> HasValidInvoiceAsync(Guid orderId, CancellationToken cancellationToken);

    Task<PagedResult<OrderInvoiceListItem>> SearchAsync(
        InvoiceFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken);

    void Add(OrderInvoice invoice);

    void Update(OrderInvoice invoice);
}

/// <summary>Projeção de listagem (join nota×pedido×cliente) — evita N+1.</summary>
public sealed record OrderInvoiceListItem(
    Guid Id,
    Guid OrderId,
    string OrderNumber,
    Guid CustomerId,
    string CustomerName,
    string InvoiceNumber,
    string InvoiceKey,
    bool IsCancelled,
    DateTime CreatedAt);
