using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Carts.Dtos;
using Store.Application.Common;
using Store.Domain.Carts;
using Store.Domain.Customers;

namespace Store.Application.Carts.Commands;

/// <summary>
/// Substitui TODO o conteúdo do carrinho do cliente pelo conjunto informado.
/// Usado para o "write-through" do carrinho local enquanto o usuário está logado
/// (inclui propagar remoções). Respeita estoque; produtos inexistentes são
/// ignorados. Cria o carrinho se necessário.
/// </summary>
public sealed record ReplaceCartItemsCommand(Guid CustomerId, IReadOnlyList<CartItemInput> Items)
    : ICommand<CartDto>;

internal sealed class ReplaceCartItemsCommandHandler : ICommandHandler<ReplaceCartItemsCommand, CartDto>
{
    private readonly ICartRepository _carts;
    private readonly ICustomerRepository _customers;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public ReplaceCartItemsCommandHandler(
        ICartRepository carts,
        ICustomerRepository customers,
        IProductRepository products,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _carts = carts;
        _customers = customers;
        _products = products;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<CartDto> HandleAsync(ReplaceCartItemsCommand command, CancellationToken cancellationToken)
    {
        _ = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        var cart = await _carts.GetByCustomerIdAsync(command.CustomerId, cancellationToken);
        var isNew = cart is null;
        cart ??= new Cart(command.CustomerId, _clock.UtcNow);

        cart.Clear();

        foreach (var item in command.Items)
        {
            if (item.Quantity <= 0) continue;

            var product = await _products.GetByIdAsync(item.ProductId, cancellationToken);
            if (product is null) continue;

            cart.AddItem(product, item.Quantity);
        }

        cart.Touch(_clock.UtcNow);
        if (isNew)
            _carts.Add(cart);
        else
            _carts.Update(cart);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return cart.Adapt<CartDto>();
    }
}
