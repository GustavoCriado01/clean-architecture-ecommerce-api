using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Observability;
using Store.Domain.Exceptions;
using Store.Domain.Inventory;
using Store.Domain.Orders;
using Store.Domain.Products;

namespace Store.Application.Inventory;

internal sealed class InventoryReservationService : IInventoryReservationService
{
    private readonly IInventoryReservationRepository _reservations;
    private readonly IProductRepository _products;
    private readonly IOrderRepository _orders;
    private readonly IInventoryMovementService _movements;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<InventoryReservationService> _logger;
    private readonly int _expirationMinutes;

    public InventoryReservationService(
        IInventoryReservationRepository reservations,
        IProductRepository products,
        IOrderRepository orders,
        IInventoryMovementService movements,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ILogger<InventoryReservationService> logger,
        IOptions<InventoryReservationOptions> options)
    {
        _reservations = reservations;
        _products = products;
        _orders = orders;
        _movements = movements;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger;
        _expirationMinutes = Math.Max(1, options.Value.ExpirationMinutes);
    }

    public async Task CreateReservationsForOrderAsync(
        Guid orderId,
        Guid customerId,
        string orderNumber,
        IReadOnlyList<(Product Product, int Quantity)> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0) return;

        var productIds = items.Select(i => i.Product.Id).Distinct().ToArray();
        await _reservations.LockProductsForUpdateAsync(productIds, cancellationToken);

        var now = _clock.UtcNow;
        var expiresAt = now.AddMinutes(_expirationMinutes);

        foreach (var (product, quantity) in items)
        {
            var reserved = await _reservations.GetActiveReservedQuantityAsync(product.Id, cancellationToken);
            var available = product.Stock - reserved;
            if (available < quantity)
            {
                // ADR-049: só IDs/SKU/quantidades — sem dado pessoal.
                _logger.LogEvent(LogEvents.InventoryInsufficient, "Estoque insuficiente no checkout.",
                    new Dictionary<string, object?>
                    {
                        [LogFields.OrderId] = orderId,
                        [LogFields.ProductId] = product.Id,
                        [LogFields.Sku] = product.Sku.Value,
                        [LogFields.Quantity] = quantity,
                        [LogFields.PreviousStock] = Math.Max(0, available),
                    }, LogLevel.Warning);
                throw new InsufficientStockException(
                    $"Estoque insuficiente para \"{product.Name}\". Disponível: {Math.Max(0, available)}, solicitado: {quantity}.");
            }

            var reservation = new InventoryReservation(product.Id, orderId, customerId, quantity, now, expiresAt);
            _reservations.Add(reservation);
            await _movements.RecordReservationCreatedAsync(product, reservation, reserved, orderNumber, cancellationToken);
            _logger.LogEvent(LogEvents.InventoryReserved, "Reserva de estoque criada.",
                new Dictionary<string, object?>
                {
                    [LogFields.OrderId] = orderId,
                    [LogFields.ProductId] = product.Id,
                    [LogFields.Sku] = product.Sku.Value,
                    [LogFields.InventoryReservationId] = reservation.Id,
                    [LogFields.Quantity] = quantity,
                });
        }
    }

    public async Task<bool> HasActiveReservationsAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var reservations = await _reservations.GetByOrderIdAsync(orderId, cancellationToken);
        return reservations.Any(r => r.IsActive);
    }

    public async Task ConsumeReservationsAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdAsync(orderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), orderId);

        var reservations = await _reservations.GetByOrderIdAsync(orderId, cancellationToken);
        var now = _clock.UtcNow;

        foreach (var item in order.Items)
        {
            // IDEMPOTÊNCIA (ADR-040): se já há reserva CONSUMIDA para (pedido, produto),
            // a baixa já ocorreu — não decrementa de novo (evita baixa dupla em
            // aprovação repetida/concorrente). O índice único de InventoryMovement.DedupKey
            // é a última linha de defesa sob concorrência real.
            if (reservations.Any(r => r.ProductId == item.ProductId && r.Status == ReservationStatus.Consumed))
                continue;

            var product = await _products.GetByIdAsync(item.ProductId, cancellationToken)
                ?? throw new NotFoundException(nameof(Product), item.ProductId);

            var physicalBefore = product.Stock;
            var reservedActive = await _reservations.GetActiveReservedQuantityAsync(item.ProductId, cancellationToken);

            product.DecreaseStock(item.Quantity);
            _products.Update(product);

            var active = reservations.FirstOrDefault(r => r.ProductId == item.ProductId && r.IsActive);
            if (active is not null)
            {
                active.Consume(now);
                _reservations.Update(active);
                await _movements.RecordReservationConsumedAsync(
                    product, active, physicalBefore, reservedActive, order.OrderNumber, cancellationToken);
            }
            else
            {
                // Reserva expirou antes do pagamento: consome direto (sem oversell)
                // e registra para auditoria (reservedBefore sintético = quantidade).
                var consumed = new InventoryReservation(
                    item.ProductId, orderId, order.CustomerId, item.Quantity, now, now.AddMinutes(_expirationMinutes));
                consumed.Consume(now);
                _reservations.Add(consumed);
                await _movements.RecordReservationConsumedAsync(
                    product, consumed, physicalBefore, item.Quantity, order.OrderNumber, cancellationToken);
            }
        }
    }

    public async Task ReleaseReservationsAsync(Guid orderId, string? orderNumber, CancellationToken cancellationToken)
    {
        var reservations = await _reservations.GetByOrderIdAsync(orderId, cancellationToken);
        var now = _clock.UtcNow;
        foreach (var reservation in reservations.Where(r => r.IsActive))
        {
            var product = await _products.GetByIdAsync(reservation.ProductId, cancellationToken);
            var reservedBefore = await _reservations.GetActiveReservedQuantityAsync(reservation.ProductId, cancellationToken);

            reservation.Release(now);
            _reservations.Update(reservation);

            if (product is not null)
                await _movements.RecordReservationReleasedAsync(product, reservation, reservedBefore, orderNumber, cancellationToken);
        }
    }

    public async Task<int> RestockConsumedAsync(
        Guid orderId, string orderNumber, bool isRefund, CancellationToken cancellationToken)
    {
        var reservations = await _reservations.GetByOrderIdAsync(orderId, cancellationToken);
        var restocked = 0;
        foreach (var reservation in reservations.Where(r => r.Status == ReservationStatus.Consumed))
        {
            var product = await _products.GetByIdAsync(reservation.ProductId, cancellationToken);
            if (product is null) continue; // produto removido — ignora

            var physicalBefore = product.Stock;
            product.IncreaseStock(reservation.Quantity);
            _products.Update(product);

            if (isRefund)
                await _movements.RecordRefundAsync(product, reservation.Quantity, physicalBefore, orderId, orderNumber, cancellationToken);
            else
                await _movements.RecordCancellationAsync(product, reservation.Quantity, physicalBefore, orderId, orderNumber, cancellationToken);

            restocked++;
        }
        return restocked;
    }

    public async Task<int> ExpireReservationsAsync(int batchSize, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var expired = await _reservations.GetExpiredActiveAsync(now, batchSize, cancellationToken);
        foreach (var reservation in expired)
        {
            var product = await _products.GetByIdAsync(reservation.ProductId, cancellationToken);
            var reservedBefore = await _reservations.GetActiveReservedQuantityAsync(reservation.ProductId, cancellationToken);

            reservation.Expire(now);
            _reservations.Update(reservation);

            if (product is not null)
                await _movements.RecordReservationExpiredAsync(product, reservation, reservedBefore, cancellationToken);
        }
        if (expired.Count > 0)
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        return expired.Count;
    }

    public async Task<int> GetAvailableStockAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await _products.GetByIdAsync(productId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), productId);
        var reserved = await _reservations.GetActiveReservedQuantityAsync(productId, cancellationToken);
        return product.Stock - reserved;
    }
}
