using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Carts.Dtos;
using Store.Application.Common;
using Store.Application.Common.Dtos;
using Store.Domain.Carts;

namespace Store.Application.Carts.Queries;

public sealed record GetCartQuery(Guid CartId) : IQuery<CartDto>;

internal sealed class GetCartQueryHandler : IQueryHandler<GetCartQuery, CartDto>
{
    private readonly ICartRepository _carts;
    private readonly IProductRepository _products;

    public GetCartQueryHandler(ICartRepository carts, IProductRepository products)
    {
        _carts = carts;
        _products = products;
    }

    public async Task<CartDto> HandleAsync(GetCartQuery query, CancellationToken cancellationToken)
    {
        var cart = await _carts.GetByIdAsync(query.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), query.CartId);

        // Delete lógico (ADR-038): marca itens cujo produto foi removido/inativado
        // após entrar no carrinho como indisponíveis, para a Store exigir revisão.
        var items = new List<CartItemDto>(cart.Items.Count);
        foreach (var item in cart.Items)
        {
            var product = await _products.GetByIdAsync(item.ProductId, cancellationToken);
            var isAvailable = product is { IsDeleted: false, IsActive: true };
            items.Add(new CartItemDto(
                item.Id,
                item.ProductId,
                item.ProductName,
                new MoneyDto(item.UnitPrice.Amount, item.UnitPrice.Currency),
                item.Quantity,
                new MoneyDto(item.LineTotal.Amount, item.LineTotal.Currency),
                isAvailable));
        }

        return new CartDto(
            cart.Id,
            cart.CustomerId,
            items,
            new MoneyDto(cart.Total.Amount, cart.Total.Currency));
    }
}
