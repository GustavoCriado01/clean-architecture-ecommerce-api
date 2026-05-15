using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Carts.Dtos;
using Store.Application.Common;
using Store.Domain.Carts;

namespace Store.Application.Carts.Queries;

public sealed record GetCartQuery(Guid CartId) : IQuery<CartDto>;

internal sealed class GetCartQueryHandler : IQueryHandler<GetCartQuery, CartDto>
{
    private readonly ICartRepository _carts;

    public GetCartQueryHandler(ICartRepository carts)
    {
        _carts = carts;
    }

    public async Task<CartDto> HandleAsync(GetCartQuery query, CancellationToken cancellationToken)
    {
        var cart = await _carts.GetByIdAsync(query.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), query.CartId);

        return cart.Adapt<CartDto>();
    }
}
