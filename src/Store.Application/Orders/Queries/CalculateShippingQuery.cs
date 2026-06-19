using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Mapping;
using Store.Application.Orders.Dtos;
using Store.Domain.Carts;
using Store.Domain.Customers;

namespace Store.Application.Orders.Queries;

public sealed record CalculateShippingQuery(Guid CartId, Guid ShippingAddressId) : IQuery<ShippingQuoteDto>;

internal sealed class CalculateShippingQueryValidator : AbstractValidator<CalculateShippingQuery>
{
    public CalculateShippingQueryValidator()
    {
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.ShippingAddressId).NotEmpty();
    }
}

internal sealed class CalculateShippingQueryHandler : IQueryHandler<CalculateShippingQuery, ShippingQuoteDto>
{
    private readonly ICartRepository _carts;
    private readonly ICustomerRepository _customers;
    private readonly IShippingService _shipping;
    private readonly IValidator<CalculateShippingQuery> _validator;

    public CalculateShippingQueryHandler(
        ICartRepository carts,
        ICustomerRepository customers,
        IShippingService shipping,
        IValidator<CalculateShippingQuery> validator)
    {
        _carts = carts;
        _customers = customers;
        _shipping = shipping;
        _validator = validator;
    }

    public async Task<ShippingQuoteDto> HandleAsync(CalculateShippingQuery query, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var cart = await _carts.GetByIdAsync(query.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), query.CartId);

        var customer = await _customers.GetByIdAsync(cart.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), cart.CustomerId);

        var address = customer.Addresses.FirstOrDefault(a => a.Id == query.ShippingAddressId)?.Address
            ?? throw new NotFoundException("CustomerAddress", query.ShippingAddressId);

        var items = cart.Items
            .Select(i => new ShippingItem(i.ProductId, i.Quantity))
            .ToList();

        var calc = await _shipping.CalculateAsync(address, items, cancellationToken);
        return new ShippingQuoteDto(
            calc.Cost.ToDto(),
            calc.EstimatedDeliveryDays,
            calc.IsEstimated,
            calc.ServiceName,
            calc.Message);
    }
}
