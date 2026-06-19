using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Orders;

/// <summary>
/// Snapshot histórico do frete contratado no momento da compra (ADR-037). Versão
/// leve: custo, prazo estimado e CEP de destino. Se a tabela de frete mudar depois,
/// o pedido preserva o valor/prazo da compra. (Provider/serviço reais ficam para
/// quando houver integração logística com cotação selecionável.)
/// </summary>
public sealed class ShippingSnapshot : ValueObject
{
    public Money Cost { get; }
    public int? EstimatedDeliveryDays { get; }
    public string? DestinationZipCode { get; }
    public string? ServiceName { get; }

    /// <summary>Origem do cálculo: cotação real do provider ou estimativa de fallback (ADR-039).</summary>
    public ShippingQuoteSource Source { get; }

    /// <summary>Mensagem amigável (ex.: aviso de frete estimado). Null em cotação normal.</summary>
    public string? Message { get; }

    private ShippingSnapshot() { Cost = null!; }

    public ShippingSnapshot(
        Money cost,
        int? estimatedDeliveryDays,
        string? destinationZipCode,
        string? serviceName = null,
        ShippingQuoteSource source = ShippingQuoteSource.ProviderQuote,
        string? message = null)
    {
        if (cost is null) throw new DomainException("Custo do frete é obrigatório.");
        if (cost.IsNegative) throw new DomainException("Custo do frete não pode ser negativo.");

        Cost = cost;
        EstimatedDeliveryDays = estimatedDeliveryDays is > 0 ? estimatedDeliveryDays : null;
        DestinationZipCode = string.IsNullOrWhiteSpace(destinationZipCode) ? null : destinationZipCode.Trim();
        ServiceName = string.IsNullOrWhiteSpace(serviceName) ? null : serviceName.Trim();
        Source = source;
        Message = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
    }

    /// <summary>Conveniência: o frete foi estimado (fallback), não cotado pelo provider.</summary>
    public bool IsEstimated => Source == ShippingQuoteSource.Estimated;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Cost;
        yield return EstimatedDeliveryDays;
        yield return DestinationZipCode;
        yield return ServiceName;
        yield return Source;
        yield return Message;
    }
}
