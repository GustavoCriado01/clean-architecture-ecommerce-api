using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Customers.Dtos;
using Store.Domain.Customers;

namespace Store.Application.Customers.Queries;

public sealed record GetCustomerByIdQuery(Guid CustomerId) : IQuery<CustomerDto>;

internal sealed class GetCustomerByIdQueryHandler : IQueryHandler<GetCustomerByIdQuery, CustomerDto>
{
    private readonly ICustomerRepository _customers;

    public GetCustomerByIdQueryHandler(ICustomerRepository customers)
    {
        _customers = customers;
    }

    public async Task<CustomerDto> HandleAsync(GetCustomerByIdQuery query, CancellationToken cancellationToken)
    {
        var customer = await _customers.GetByIdAsync(query.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), query.CustomerId);

        return customer.Adapt<CustomerDto>();
    }
}
