using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Customers.Dtos;

namespace Store.Application.Customers.Queries;

public sealed record SearchCustomersQuery(
    string? Search = null,
    int Page = 1,
    int PageSize = 20,
    // Delete lógico (ADR-038): por padrão a listagem oculta clientes removidos.
    SoftDeleteScope Scope = SoftDeleteScope.NotDeleted) : IQuery<PagedResult<CustomerSummaryDto>>;

internal sealed class SearchCustomersQueryHandler
    : IQueryHandler<SearchCustomersQuery, PagedResult<CustomerSummaryDto>>
{
    private readonly ICustomerRepository _customers;

    public SearchCustomersQueryHandler(ICustomerRepository customers)
    {
        _customers = customers;
    }

    public async Task<PagedResult<CustomerSummaryDto>> HandleAsync(
        SearchCustomersQuery query,
        CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _customers.SearchAsync(query.Search, query.Scope, pagination, cancellationToken);

        var dtos = result.Items
            .Select(row => new CustomerSummaryDto(
                row.Customer.Id,
                row.Customer.Name,
                row.Customer.Email.Value,
                row.Customer.Phone,
                row.Customer.Addresses.Count,
                row.OrdersCount,
                row.Customer.IsDeleted,
                row.Customer.DeletedAt,
                row.Customer.DeleteReason))
            .ToList();

        return new PagedResult<CustomerSummaryDto>(dtos, result.Page, result.PageSize, result.TotalCount);
    }
}
