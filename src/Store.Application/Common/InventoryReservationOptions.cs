namespace Store.Application.Common;

/// <summary>Configuração da reserva de estoque (seção "InventoryReservation").</summary>
public sealed class InventoryReservationOptions
{
    public const string SectionName = "InventoryReservation";

    /// <summary>Prazo de expiração da reserva, em minutos (default 15).</summary>
    public int ExpirationMinutes { get; set; } = 15;
}
