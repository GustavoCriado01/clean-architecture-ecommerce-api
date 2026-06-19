namespace Store.Application.Common;

/// <summary>
/// Códigos estáveis de regra de negócio (ADR-044) expostos no campo <c>code</c> do
/// ProblemDetails. O frontend usa esses códigos para reagir a casos específicos
/// (ex.: pedir confirmação reforçada) sem acoplar-se ao texto da mensagem.
/// </summary>
public static class BusinessRuleCodes
{
    /// <summary>Ação sensível exige o texto de confirmação correto (número do pedido).</summary>
    public const string ConfirmationRequired = "confirmation_required";

    /// <summary>Ação sensível exige um motivo/justificativa.</summary>
    public const string ReasonRequired = "reason_required";

    /// <summary>Resolver/ignorar alerta crítico exige nota.</summary>
    public const string NoteRequired = "note_required";

    /// <summary>Ajuste manual de estoque grande exige confirmação reforçada.</summary>
    public const string StockLargeDecreaseConfirmation = "stock_large_decrease_confirmation";

    /// <summary>Estoque esperado pelo operador difere do atual (dado desatualizado).</summary>
    public const string StockConflict = "stock_conflict";

    /// <summary>Estorno já está pendente para este pagamento.</summary>
    public const string RefundAlreadyPending = "refund_already_pending";

    /// <summary>Pagamento já foi estornado.</summary>
    public const string AlreadyRefunded = "already_refunded";

    /// <summary>Cliente tentou cancelar um pedido que já foi enviado (ADR-048).</summary>
    public const string OrderAlreadyShipped = "order_already_shipped";
}
