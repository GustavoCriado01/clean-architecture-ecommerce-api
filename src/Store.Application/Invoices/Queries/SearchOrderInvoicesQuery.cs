using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Invoices.Dtos;

namespace Store.Application.Invoices.Queries;

public sealed record SearchOrderInvoicesQuery(
    string? InvoiceNumber = null,
    string? InvoiceKey = null,
    string? OrderNumber = null,
    string? CustomerTerm = null,
    bool? IsCancelled = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<OrderInvoiceSummaryDto>>;

internal sealed class SearchOrderInvoicesQueryHandler
    : IQueryHandler<SearchOrderInvoicesQuery, PagedResult<OrderInvoiceSummaryDto>>
{
    private readonly IOrderInvoiceRepository _invoices;

    public SearchOrderInvoicesQueryHandler(IOrderInvoiceRepository invoices)
    {
        _invoices = invoices;
    }

    public async Task<PagedResult<OrderInvoiceSummaryDto>> HandleAsync(
        SearchOrderInvoicesQuery query,
        CancellationToken cancellationToken)
    {
        var filters = new InvoiceFilters(
            query.InvoiceNumber,
            query.InvoiceKey,
            query.OrderNumber,
            query.CustomerTerm,
            query.IsCancelled,
            query.DateFrom,
            query.DateTo);
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _invoices.SearchAsync(filters, pagination, cancellationToken);

        var items = result.Items
            .Select(i => new OrderInvoiceSummaryDto(
                i.Id, i.OrderId, i.OrderNumber, i.CustomerId, i.CustomerName,
                i.InvoiceNumber, i.InvoiceKey, i.IsCancelled, i.CreatedAt))
            .ToList();

        return new PagedResult<OrderInvoiceSummaryDto>(items, result.Page, result.PageSize, result.TotalCount);
    }
}
