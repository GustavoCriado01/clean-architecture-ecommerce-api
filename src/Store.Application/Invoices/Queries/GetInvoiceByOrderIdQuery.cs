using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Invoices.Dtos;

namespace Store.Application.Invoices.Queries;

/// <summary>
/// Nota fiscal de um pedido (ou null se não houver). Usado pela tela do cliente
/// e pelo admin no detalhe do pedido. A verificação de propriedade é feita no
/// controller.
/// </summary>
public sealed record GetInvoiceByOrderIdQuery(Guid OrderId) : IQuery<OrderInvoiceDto?>;

internal sealed class GetInvoiceByOrderIdQueryHandler : IQueryHandler<GetInvoiceByOrderIdQuery, OrderInvoiceDto?>
{
    private readonly IOrderInvoiceRepository _invoices;

    public GetInvoiceByOrderIdQueryHandler(IOrderInvoiceRepository invoices)
    {
        _invoices = invoices;
    }

    public async Task<OrderInvoiceDto?> HandleAsync(GetInvoiceByOrderIdQuery query, CancellationToken cancellationToken)
    {
        var invoice = await _invoices.GetByOrderIdAsync(query.OrderId, cancellationToken);
        return invoice is null ? null : invoice.Adapt<OrderInvoiceDto>();
    }
}
