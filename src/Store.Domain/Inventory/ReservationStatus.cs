namespace Store.Domain.Inventory;

public enum ReservationStatus
{
    /// <summary>Reserva ativa: reduz o estoque disponível (não o físico).</summary>
    Active = 1,
    /// <summary>Reserva consumida no pagamento aprovado: estoque físico já foi reduzido.</summary>
    Consumed = 2,
    /// <summary>Reserva liberada (pagamento recusado/cancelado antes de consumir).</summary>
    Released = 3,
    /// <summary>Reserva expirada pelo job de limpeza (prazo vencido sem pagamento).</summary>
    Expired = 4
}
