using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Observability;
using Store.Application.Operations;
using Store.Domain.Operations;
using Store.Domain.Orders;
using Store.Domain.Shipping;

namespace Store.Application.Shipping;

internal sealed class ShipmentService : IShipmentService
{
    private readonly IShipmentRepository _shipments;
    private readonly IOrderRepository _orders;
    private readonly IShippingProvider _provider;
    private readonly IResilienceExecutor _resilience;
    private readonly IOperationalIssueService _issueService;
    private readonly IOperationalIssueRepository _issues;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ResilienceOptions _options;
    private readonly ILogger<ShipmentService> _logger;

    public ShipmentService(
        IShipmentRepository shipments,
        IOrderRepository orders,
        IShippingProvider provider,
        IResilienceExecutor resilience,
        IOperationalIssueService issueService,
        IOperationalIssueRepository issues,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IOptions<ResilienceOptions> options,
        ILogger<ShipmentService> logger)
    {
        _shipments = shipments;
        _orders = orders;
        _provider = provider;
        _resilience = resilience;
        _issueService = issueService;
        _issues = issues;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _options = options.Value;
        _logger = logger;
    }

    public async Task CreateForPaidOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        // Idempotência: um frete por pedido. Se já existe, não recria.
        var existing = await _shipments.GetByOrderIdAsync(orderId, cancellationToken);
        if (existing is not null) return;

        var shipment = Shipment.RequestCreation(orderId, _clock.UtcNow);
        _shipments.Add(shipment);

        await AttemptCreationAsync(shipment, orderId, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RetryCreationAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await _shipments.GetByIdAsync(shipmentId, cancellationToken)
            ?? throw new NotFoundException(nameof(Shipment), shipmentId);

        if (shipment.Status is not (ShipmentStatus.PendingCreation or ShipmentStatus.CreationFailed))
            return; // nada a fazer (já criado/cancelado/em revisão)

        var order = await _orders.GetByIdAsync(shipment.OrderId, cancellationToken);
        // Pedido não quer mais frete (cancelado/expirado/falho): encerra o frete.
        if (order is null || order.Status is OrderStatus.Canceled or OrderStatus.Expired or OrderStatus.Failed)
        {
            if (shipment.CanTransitionTo(ShipmentStatus.Cancelled))
            {
                shipment.MarkCancelled(_clock.UtcNow);
                _shipments.Update(shipment);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            return;
        }

        if (shipment.Status == ShipmentStatus.CreationFailed)
            shipment.RetryCreation(_clock.UtcNow); // → PendingCreation, RetryCount++

        await AttemptCreationAsync(shipment, shipment.OrderId, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RequestCancelForOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var shipment = await _shipments.GetByOrderIdAsync(orderId, cancellationToken);
        if (shipment is null) return;

        // Sem frete criado no provider ainda: basta encerrar localmente.
        if (shipment.Status is ShipmentStatus.PendingCreation or ShipmentStatus.CreationFailed)
        {
            if (shipment.CanTransitionTo(ShipmentStatus.Cancelled))
            {
                shipment.MarkCancelled(_clock.UtcNow);
                _shipments.Update(shipment);
            }
            return;
        }

        // Frete já criado: solicita cancelamento ao provider.
        if (shipment.Status is not (ShipmentStatus.Created or ShipmentStatus.LabelGenerated))
            return; // shipped/delivered/terminal — não cancela por aqui (regra de envio)

        shipment.RequestCancel(_clock.UtcNow);

        ShipmentCancelResult result;
        try
        {
            result = await _provider.CancelShipmentAsync(orderId, shipment.ExternalShipmentId!, cancellationToken);
        }
        catch (Exception ex)
        {
            result = new ShipmentCancelResult(false, ex.Message);
        }

        if (result.Success)
        {
            shipment.MarkCancelled(_clock.UtcNow);
        }
        else
        {
            shipment.MarkCancelFailed(result.Error ?? "Falha ao cancelar o frete.", _clock.UtcNow);
            await _issueService.RaiseAsync(
                orderId,
                OperationalIssueType.ShipmentCancelFailed,
                OperationalIssueSeverity.High,
                $"Falha ao cancelar o frete do pedido no provider: {result.Error}",
                cancellationToken,
                shipmentId: shipment.Id);
        }

        _shipments.Update(shipment);
    }

    private async Task AttemptCreationAsync(Shipment shipment, Guid orderId, CancellationToken cancellationToken)
    {
        // ADR-039: timeout + retry com backoff + circuit breaker (pipeline
        // "shipment-creation"). A idempotency key estável (orderId) garante que
        // re-tentativas não dupliquem o frete no provider.
        ShipmentCreationResult result;
        try
        {
            result = await _resilience.ExecuteAsync(
                ResiliencePipelines.ShipmentCreation,
                "create-shipment",
                token => _provider.CreateShipmentAsync(orderId, orderId.ToString("N"), token),
                cancellationToken);
        }
        catch (Exception ex)
        {
            result = new ShipmentCreationResult(false, null, null, ex.Message);
        }

        // Nota: o shipment já é rastreado (Added em CreateForPaidOrderAsync ou
        // carregado em RetryCreationAsync). Mutações são persistidas pelo change
        // tracker — NÃO chamar Update (em entidade Added, Update vira UPDATE de
        // linha inexistente → DbUpdateConcurrencyException).
        if (result.Success && !string.IsNullOrWhiteSpace(result.ExternalShipmentId))
        {
            shipment.MarkCreated(result.ExternalShipmentId!, result.TrackingCode, _clock.UtcNow);

            // Sucesso após falhas anteriores: resolve a issue aberta, se houver.
            var open = await _issues.GetOpenByOrderAndTypeAsync(
                orderId, OperationalIssueType.ShipmentCreationFailedAfterPayment, cancellationToken);
            if (open is not null && !open.IsTerminal())
                open.Resolve("Frete criado com sucesso na nova tentativa.", _clock.UtcNow);

            _logger.LogEvent(LogEvents.ShipmentCreated, "Frete criado para o pedido.",
                new Dictionary<string, object?>
                {
                    [LogFields.OrderId] = orderId,
                    [LogFields.ShipmentId] = shipment.Id,
                    [LogFields.ShippingIntegrationId] = result.ExternalShipmentId,
                    [LogFields.TrackingNumber] = result.TrackingCode,
                });
            return;
        }

        // Falha: pedido permanece pago (NÃO cancela). Gera issue para a operação.
        shipment.MarkCreationFailed(result.Error ?? "Falha na criação do frete.", _clock.UtcNow);

        _logger.LogEvent(LogEvents.ShipmentCreationFailed, "Falha ao criar o frete do pedido.",
            new Dictionary<string, object?>
            {
                [LogFields.OrderId] = orderId,
                [LogFields.ShipmentId] = shipment.Id,
                [LogFields.Attempt] = shipment.RetryCount,
                [LogFields.SanitizedErrorMessage] = result.Error,
            }, LogLevel.Warning);

        if (shipment.RetryCount >= _options.ShipmentCreationMaxRetries)
        {
            // Esgotou as tentativas: frete e pedido vão para revisão manual.
            shipment.FlagForManualReview(result.Error, _clock.UtcNow);

            var order = await _orders.GetByIdAsync(orderId, cancellationToken);
            if (order is not null && order.CanTransitionTo(OrderStatus.RequiresManualReview))
            {
                order.FlagForManualReview("Criação de frete falhou após esgotar as tentativas.");
                _orders.Update(order);
            }

            var issue = await _issueService.RaiseAsync(
                orderId,
                OperationalIssueType.ShipmentCreationFailedAfterPayment,
                OperationalIssueSeverity.Critical,
                $"Criação de frete falhou {shipment.RetryCount}x — revisão manual. Último erro: {result.Error}",
                cancellationToken,
                shipmentId: shipment.Id);
            issue.Fail(result.Error ?? "Falha definitiva na criação do frete.", _clock.UtcNow);
        }
        else
        {
            await _issueService.RaiseAsync(
                orderId,
                OperationalIssueType.ShipmentCreationFailedAfterPayment,
                OperationalIssueSeverity.High,
                $"Criação de frete falhou (tentativa {shipment.RetryCount + 1}). Será reprocessada. Erro: {result.Error}",
                cancellationToken,
                shipmentId: shipment.Id);
            _logger.LogWarning("Criação de frete falhou para o pedido {OrderId}: {Error}", orderId, result.Error);
        }
    }
}
