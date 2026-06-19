using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Invoices.Dtos;
using Store.Domain.Invoices;

namespace Store.Application.Invoices.Queries;

public sealed record GetOrderInvoiceByIdQuery(Guid InvoiceId) : IQuery<OrderInvoiceDto>;

internal sealed class GetOrderInvoiceByIdQueryHandler : IQueryHandler<GetOrderInvoiceByIdQuery, OrderInvoiceDto>
{
    private readonly IOrderInvoiceRepository _invoices;

    public GetOrderInvoiceByIdQueryHandler(IOrderInvoiceRepository invoices)
    {
        _invoices = invoices;
    }

    public async Task<OrderInvoiceDto> HandleAsync(GetOrderInvoiceByIdQuery query, CancellationToken cancellationToken)
    {
        var invoice = await _invoices.GetByIdAsync(query.InvoiceId, cancellationToken);
        if (invoice is null || invoice.IsDeleted)
            throw new NotFoundException(nameof(OrderInvoice), query.InvoiceId);

        return invoice.Adapt<OrderInvoiceDto>();
    }
}
