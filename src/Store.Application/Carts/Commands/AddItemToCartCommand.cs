using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.FeatureFlags;
using Store.Domain.Carts;
using Store.Domain.Products;

namespace Store.Application.Carts.Commands;

public sealed record AddItemToCartCommand(Guid CartId, Guid ProductId, int Quantity) : ICommand;

internal sealed class AddItemToCartCommandValidator : AbstractValidator<AddItemToCartCommand>
{
    public AddItemToCartCommandValidator()
    {
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}

internal sealed class AddItemToCartCommandHandler : ICommandHandler<AddItemToCartCommand>
{
    private readonly ICartRepository _carts;
    private readonly IProductRepository _products;
    private readonly IFeatureFlagService _featureFlags;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<AddItemToCartCommand> _validator;

    public AddItemToCartCommandHandler(
        ICartRepository carts,
        IProductRepository products,
        IFeatureFlagService featureFlags,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<AddItemToCartCommand> validator)
    {
        _carts = carts;
        _products = products;
        _featureFlags = featureFlags;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task HandleAsync(AddItemToCartCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        // KILL SWITCH / MANUTENÇÃO (ADR-046/048): desligar o carrinho ou ligar a
        // manutenção impede adicionar itens. Navegação no catálogo continua liberada.
        await _featureFlags.RequireEnabledAsync(
            FeatureFlagKeys.Store.CartEnabled,
            "O carrinho está temporariamente indisponível. Tente novamente em alguns minutos.",
            cancellationToken);
        if (await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Store.MaintenanceModeEnabled, cancellationToken))
            throw new FeatureDisabledException(
                FeatureFlagKeys.Store.MaintenanceModeEnabled,
                "A loja está em manutenção no momento. Tente novamente em alguns minutos.");

        var cart = await _carts.GetByIdAsync(command.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), command.CartId);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        cart.AddItem(product, command.Quantity);
        cart.Touch(_clock.UtcNow);
        _carts.Update(cart);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
