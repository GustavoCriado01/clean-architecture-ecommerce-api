using FluentValidation;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.FeatureFlags;
using Store.Application.Inventory;
using Store.Application.Observability;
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
    private readonly ICategoryRepository _categories;
    private readonly IOrderRepository _orders;
    private readonly ICouponRepository _coupons;
    private readonly IShippingService _shipping;
    private readonly IInventoryReservationService _reservations;
    private readonly IAbandonedCartRecoveryService _cartRecovery;
    private readonly IIdempotencyService _idempotency;
    private readonly IIdempotencyContext _idempotencyContext;
    private readonly IFeatureFlagService _featureFlags;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateOrderFromCartCommand> _validator;
    private readonly ILogger<CreateOrderFromCartCommandHandler> _logger;

    public CreateOrderFromCartCommandHandler(
        ICartRepository carts,
        ICustomerRepository customers,
        IProductRepository products,
        ICategoryRepository categories,
        IOrderRepository orders,
        ICouponRepository coupons,
        IShippingService shipping,
        IInventoryReservationService reservations,
        IAbandonedCartRecoveryService cartRecovery,
        IIdempotencyService idempotency,
        IIdempotencyContext idempotencyContext,
        IFeatureFlagService featureFlags,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<CreateOrderFromCartCommand> validator,
        ILogger<CreateOrderFromCartCommandHandler> logger)
    {
        _logger = logger;
        _carts = carts;
        _customers = customers;
        _products = products;
        _categories = categories;
        _orders = orders;
        _coupons = coupons;
        _shipping = shipping;
        _reservations = reservations;
        _cartRecovery = cartRecovery;
        _idempotency = idempotency;
        _idempotencyContext = idempotencyContext;
        _featureFlags = featureFlags;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(CreateOrderFromCartCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        _logger.LogEvent(LogEvents.CheckoutStarted, "Checkout iniciado.", LogFields.CartId, command.CartId);

        // KILL SWITCH / MANUTENÇÃO (ADR-046/048): o backend é a barreira real — o
        // storefront também bloqueia, mas não confiamos só no cliente. Desligar o
        // checkout ou ligar a manutenção impede criar novos pedidos.
        await EnsureCheckoutAvailableAsync(cancellationToken);

        var cart = await _carts.GetByIdAsync(command.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), command.CartId);

        // IDEMPOTÊNCIA (ADR-040): a chave vem do header (frontend) ou cai no fallback
        // derivado do carrinho + sua versão (UpdatedAt) — duplo clique/retry/duas
        // requisições concorrentes do MESMO carrinho não geram dois pedidos. A
        // unicidade de (Scope, Key) no banco arbitra a corrida. O Begin vem ANTES da
        // checagem de "carrinho vazio": no replay, o carrinho já foi esvaziado, mas a
        // resposta idempotente devolve o pedido existente (não "carrinho vazio").
        var idempotencyKey = _idempotencyContext.Key
            ?? $"checkout:{cart.Id:N}:{cart.UpdatedAt.Ticks}";
        var requestHash = IdempotencyHash.Of(
            command.CartId, command.ShippingAddressId, command.CouponCode);
        var begin = await _idempotency.BeginAsync(
            IdempotencyScopes.Checkout, idempotencyKey, requestHash, cancellationToken);
        if (begin.Outcome == IdempotencyOutcome.AlreadyCompleted && begin.ReferenceId is { } existingOrderId)
        {
            _logger.LogEvent(LogEvents.CheckoutIdempotencyHit, "Checkout idempotente: pedido existente retornado.",
                new Dictionary<string, object?>
                {
                    [LogFields.CartId] = command.CartId,
                    [LogFields.OrderId] = existingOrderId,
                    [LogFields.IdempotencyKey] = idempotencyKey,
                });
            return existingOrderId;
        }
        if (begin.Outcome == IdempotencyOutcome.InProgress)
        {
            _logger.LogEvent(LogEvents.CheckoutIdempotencyInProgress, "Checkout já em andamento para a mesma chave.",
                LogFields.IdempotencyKey, idempotencyKey, LogLevel.Warning);
            throw new IdempotencyInProgressException();
        }

        try
        {
            return await CreateAsync(command, cart, idempotencyKey, cancellationToken);
        }
        catch
        {
            // Libera a chave para nova tentativa (a falha não foi concluída).
            await _idempotency.FailAsync(IdempotencyScopes.Checkout, idempotencyKey, cancellationToken);
            throw;
        }
    }

    private async Task EnsureCheckoutAvailableAsync(CancellationToken cancellationToken)
    {
        if (!await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Store.CheckoutEnabled, cancellationToken))
        {
            _logger.LogEvent(LogEvents.CheckoutBlocked, "Checkout bloqueado por kill switch.",
                LogFields.FlagKey, FeatureFlagKeys.Store.CheckoutEnabled, LogLevel.Warning);
            throw new FeatureDisabledException(
                FeatureFlagKeys.Store.CheckoutEnabled,
                "O checkout está temporariamente indisponível. Tente novamente em alguns minutos.");
        }

        // MaintenanceMode é invertida: LIGADA = loja em manutenção.
        if (await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Store.MaintenanceModeEnabled, cancellationToken))
        {
            _logger.LogEvent(LogEvents.CheckoutBlocked, "Checkout bloqueado: loja em manutenção.",
                LogFields.FlagKey, FeatureFlagKeys.Store.MaintenanceModeEnabled, LogLevel.Warning);
            throw new FeatureDisabledException(
                FeatureFlagKeys.Store.MaintenanceModeEnabled,
                "A loja está em manutenção no momento. Tente novamente em alguns minutos.");
        }
    }

    private async Task<Guid> CreateAsync(
        CreateOrderFromCartCommand command, Cart cart, string idempotencyKey, CancellationToken cancellationToken)
    {
        if (cart.Items.Count == 0)
            throw new ValidationException("Carrinho vazio.");

        var customer = await _customers.GetByIdAsync(cart.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), cart.CustomerId);

        // Delete lógico (ADR-038): cliente removido não finaliza compra.
        if (customer.IsDeleted)
            throw new BusinessRuleException("Cliente removido não pode finalizar compra.");

        // HOTFIX — política de confirmação: bloqueia o checkout quando o e-mail
        // não foi confirmado e o cadastro já passou de 30 dias.
        if (customer.IsPurchaseBlocked(_clock.UtcNow))
            throw new PurchaseBlockedException();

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
        var shipping = await _shipping.CalculateAsync(shippingAddress, shippingItems, cancellationToken);

        Domain.Coupons.Coupon? coupon = null;
        if (!string.IsNullOrWhiteSpace(command.CouponCode))
        {
            coupon = await _coupons.GetByCodeAsync(command.CouponCode.Trim().ToUpperInvariant(), cancellationToken)
                ?? throw new NotFoundException("Coupon", command.CouponCode);
        }

        // SNAPSHOT (ADR-037): resolve o nome da categoria de cada produto para
        // congelar no item. Poucas categorias por pedido — busca por id distinto.
        var categoryNames = new Dictionary<Guid, string>();
        foreach (var categoryId in productEntries.Select(p => p.Product.CategoryId).Distinct())
        {
            var category = await _categories.GetByIdAsync(categoryId, cancellationToken);
            if (category is not null) categoryNames[categoryId] = category.Name;
        }

        var orderNumber = $"ORD-{_clock.UtcNow:yyyyMMddHHmmssfff}";
        var order = Order.Create(
            orderNumber,
            customer,
            shippingAddress,
            productEntries,
            shipping.Cost,
            coupon,
            _clock.UtcNow,
            categoryNames,
            shipping.EstimatedDeliveryDays,
            shippingSource: shipping.Source,
            shippingServiceName: shipping.ServiceName,
            shippingMessage: shipping.Message,
            cartId: cart.Id);

        // RESERVA DE ESTOQUE: não decrementa o físico aqui. Cria reservas ativas
        // (com lock pessimista + validação de disponível) dentro de uma transação
        // — o físico só cai quando o pagamento for aprovado (consumo).
        var orderId = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _reservations.CreateReservationsForOrderAsync(order.Id, customer.Id, order.OrderNumber, productEntries, ct);

            if (coupon is not null)
            {
                coupon.Use(order.Subtotal, _clock.UtcNow);
                _coupons.Update(coupon);
            }

            cart.Clear();
            cart.Touch(_clock.UtcNow);
            _carts.Update(cart);

            _orders.Add(order);

            // Recuperação de carrinho abandonado: se este carrinho tinha uma
            // recuperação ativa (cliente voltou pelo e-mail), marca conversão.
            // No-op quando não há recuperação. Persistido pelo SaveChanges abaixo.
            await _cartRecovery.MarkRecoveredForCartAsync(cart.Id, order.Id, ct);

            await _unitOfWork.SaveChangesAsync(ct);
            return order.Id;
        }, cancellationToken);

        // Guarda a referência para repetir a resposta de forma idempotente (ADR-040).
        // A liberação da chave em caso de falha é feita pelo catch do HandleAsync.
        await _idempotency.CompleteAsync(IdempotencyScopes.Checkout, idempotencyKey, "Order", orderId, cancellationToken);

        _logger.LogEvent(LogEvents.CheckoutOrderCreated, "Pedido criado a partir do carrinho.",
            new Dictionary<string, object?>
            {
                [LogFields.OrderId] = orderId,
                [LogFields.OrderNumber] = order.OrderNumber,
                [LogFields.CartId] = cart.Id,
                [LogFields.CustomerId] = customer.Id,
                [LogFields.IdempotencyKey] = idempotencyKey,
                [LogFields.CouponCode] = command.CouponCode,
                [LogFields.ShippingSource] = shipping.Source.ToString(),
                [LogFields.TotalAmount] = order.Total.Amount,
            });
        return orderId;
    }
}
