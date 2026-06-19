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
/// União do carrinho local (anônimo) com o carrinho do backend no login.
/// Estratégia: UNIÃO — todo produto de ambos os lados permanece. Para um produto
/// presente nos dois, a quantidade final é o MÁXIMO entre local e backend
/// (nunca soma, nunca perde), sempre respeitando o estoque. Produtos inexistentes
/// são ignorados. Cria o carrinho do cliente se ainda não existir.
/// </summary>
public sealed record SyncCartCommand(Guid CustomerId, IReadOnlyList<CartItemInput> Items)
    : ICommand<CartDto>;

internal sealed class SyncCartCommandHandler : ICommandHandler<SyncCartCommand, CartDto>
{
    private readonly ICartRepository _carts;
    private readonly ICustomerRepository _customers;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public SyncCartCommandHandler(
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

    public async Task<CartDto> HandleAsync(SyncCartCommand command, CancellationToken cancellationToken)
    {
        _ = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        var cart = await _carts.GetByCustomerIdAsync(command.CustomerId, cancellationToken);
        var isNew = cart is null;
        cart ??= new Cart(command.CustomerId, _clock.UtcNow);

        foreach (var item in command.Items)
        {
            if (item.Quantity <= 0) continue;

            var product = await _products.GetByIdAsync(item.ProductId, cancellationToken);
            if (product is null) continue; // produto removido: ignora, não falha o login

            var existing = cart.Items.FirstOrDefault(i => i.ProductId == item.ProductId);
            var current = existing?.Quantity ?? 0;
            var target = Math.Max(current, item.Quantity);
            if (target <= current) continue;

            if (existing is null)
                cart.AddItem(product, target);
            else
                cart.ChangeItemQuantity(product, target);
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
