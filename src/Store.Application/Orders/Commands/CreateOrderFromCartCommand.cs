using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Carts;
using Store.Domain.Customers;
using Store.Domain.Orders;
using Store.Domain.Products;
using Store.Domain.ValueObjects;

namespace Store.Application.Orders.Commands;

public sealed record CreateOrderFromCartCommand(
    Guid CartId,
    Guid ShippingAddressId,
    string? CouponCode = null) : ICommand<Guid>;

internal sealed class CreateOrderFromCartCommandValidator : AbstractValidator<CreateOrderFromCartCommand>
{
    public CreateOrderFromCartCommandValidator()
    {
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.ShippingAddressId).NotEmpty();
        RuleFor(x => x.CouponCode).MaximumLength(50);
    }
}

internal sealed class CreateOrderFromCartCommandHandler : ICommandHandler<CreateOrderFromCartCommand, Guid>
{
    private readonly ICartRepository _carts;
    private readonly ICustomerRepository _customers;
    private readonly IProductRepository _products;
    private readonly IOrderRepository _orders;
    private readonly ICouponRepository _coupons;
    private readonly IShippingService _shipping;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateOrderFromCartCommand> _validator;

    public CreateOrderFromCartCommandHandler(
        ICartRepository carts,
        ICustomerRepository customers,
        IProductRepository products,
        IOrderRepository orders,
        ICouponRepository coupons,
        IShippingService shipping,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<CreateOrderFromCartCommand> validator)
    {
        _carts = carts;
        _customers = customers;
        _products = products;
        _orders = orders;
        _coupons = coupons;
        _shipping = shipping;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(CreateOrderFromCartCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var cart = await _carts.GetByIdAsync(command.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), command.CartId);

        if (cart.Items.Count == 0)
            throw new ValidationException("Carrinho vazio.");

        var customer = await _customers.GetByIdAsync(cart.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), cart.CustomerId);

        var shippingAddress = customer.Addresses.FirstOrDefault(a => a.Id == command.ShippingAddressId)?.Address
            ?? throw new NotFoundException("CustomerAddress", command.ShippingAddressId);

        var productEntries = new List<(Product Product, int Quantity)>();
        foreach (var item in cart.Items)
        {
            var product = await _products.GetByIdAsync(item.ProductId, cancellationToken)
                ?? throw new NotFoundException(nameof(Product), item.ProductId);
            productEntries.Add((product, item.Quantity));
        }

        var shippingItems = cart.Items.Select(i => new ShippingItem(i.ProductId, i.Quantity)).ToList();
        var shippingCost = await _shipping.CalculateAsync(shippingAddress, shippingItems, cancellationToken);

        Domain.Coupons.Coupon? coupon = null;
        if (!string.IsNullOrWhiteSpace(command.CouponCode))
        {
            coupon = await _coupons.GetByCodeAsync(command.CouponCode.Trim().ToUpperInvariant(), cancellationToken)
                ?? throw new NotFoundException("Coupon", command.CouponCode);
        }

        var orderNumber = $"ORD-{_clock.UtcNow:yyyyMMddHHmmssfff}";
        var order = Order.Create(
            orderNumber,
            customer,
            shippingAddress,
            productEntries,
            shippingCost,
            coupon,
            _clock.UtcNow);

        foreach (var (product, qty) in productEntries)
        {
            product.DecreaseStock(qty);
            _products.Update(product);
        }

        if (coupon is not null)
        {
            coupon.Use(order.Subtotal, _clock.UtcNow);
            _coupons.Update(coupon);
        }

        cart.Clear();
        _carts.Update(cart);

        _orders.Add(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return order.Id;
    }
}
