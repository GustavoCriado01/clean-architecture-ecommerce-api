using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Payments.Dtos;
using Store.Domain.Payments;

namespace Store.Application.Payments.Queries;

public sealed record SearchPaymentsQuery(
    PaymentStatus? Status = null,
    Guid? OrderId = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? OrderNumber = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<PaymentDto>>;

internal sealed class SearchPaymentsQueryHandler
    : IQueryHandler<SearchPaymentsQuery, PagedResult<PaymentDto>>
{
    private readonly IPaymentRepository _payments;

    public SearchPaymentsQueryHandler(IPaymentRepository payments)
    {
        _payments = payments;
    }

    public async Task<PagedResult<PaymentDto>> HandleAsync(
        SearchPaymentsQuery query,
        CancellationToken cancellationToken)
    {
        var filters = new PaymentFilters(
            query.Status,
            query.OrderId,
            query.DateFrom,
            query.DateTo,
            query.OrderNumber);
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _payments.SearchAsync(filters, pagination, cancellationToken);

        return new PagedResult<PaymentDto>(
            result.Items.Select(p => p.Adapt<PaymentDto>()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
