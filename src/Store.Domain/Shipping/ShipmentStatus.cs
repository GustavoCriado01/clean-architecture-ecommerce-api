namespace Store.Domain.Shipping;

/// <summary>
/// Ciclo de vida de um <see cref="Shipment"/> (frete de um pedido). Separa o
/// fluxo logístico do status comercial do pedido — o frete pode falhar ou ser
/// cancelado sem que o pedido mude de estado automaticamente (ADR-034/035).
/// </summary>
public enum ShipmentStatus
{
    /// <summary>Frete ainda não solicitado (estado inicial).</summary>
    NotRequested = 1,

    /// <summary>Criação solicitada ao provider, aguardando confirmação/retry.</summary>
    PendingCreation = 2,

    /// <summary>Frete criado com sucesso no provider.</summary>
    Created = 3,

    /// <summary>A criação falhou; será reprocessada pelo Worker ou pelo Admin.</summary>
    CreationFailed = 4,

    /// <summary>Etiqueta/postagem gerada.</summary>
    LabelGenerated = 5,

    /// <summary>Pacote despachado.</summary>
    Shipped = 6,

    /// <summary>Entregue ao cliente.</summary>
    Delivered = 7,

    /// <summary>Cancelamento solicitado ao provider, aguardando confirmação.</summary>
    CancelRequested = 8,

    /// <summary>Frete cancelado.</summary>
    Cancelled = 9,

    /// <summary>O cancelamento falhou no provider; exige revisão manual.</summary>
    CancelFailed = 10,

    /// <summary>Estado inconsistente que exige revisão manual.</summary>
    RequiresManualReview = 11
}
