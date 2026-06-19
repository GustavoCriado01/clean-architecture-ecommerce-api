namespace Store.Domain.Finance;

/// <summary>
/// Natureza de uma divergência entre a fonte interna (pagamentos do e-commerce) e a
/// fonte externa (gateway) numa reconciliação financeira (ADR-042). <see cref="None"/>
/// representa um item conciliado corretamente — em geral NÃO é persistido (só os que
/// exigem atenção viram <see cref="FinancialReconciliationItem"/>).
/// </summary>
public enum FinancialDivergenceType
{
    /// <summary>Casou com o provider, dentro da tolerância; só taxa esperada. Não é erro.</summary>
    None = 0,

    /// <summary>Valor BRUTO interno diferente do bruto do provider, além da tolerância.</summary>
    AmountMismatch = 1,

    /// <summary>Status interno incompatível com o status do provider.</summary>
    StatusMismatch = 2,

    /// <summary>Pagamento interno aprovado sem correspondente no provider.</summary>
    MissingInProvider = 3,

    /// <summary>Registro no provider sem pagamento interno (webhook perdido / falha de persistência).</summary>
    MissingInternally = 4,

    /// <summary>Taxa cobrada pelo provider fora da faixa esperada.</summary>
    FeeMismatch = 5,

    /// <summary>Estorno divergente entre interno e provider.</summary>
    RefundMismatch = 6,

    /// <summary>Provider sinalizou chargeback/disputa.</summary>
    ChargebackDetected = 7,

    /// <summary>Pendência antiga no provider (sem desfecho).</summary>
    ProviderPending = 8,

    /// <summary>Pendência antiga internamente (ex.: cobrança incerta não reconciliada).</summary>
    InternalPending = 9,

    /// <summary>Pagamento aprovado tardiamente (ADR-034) detectado na conciliação.</summary>
    LateApproved = 10,

    /// <summary>Mais de um pagamento interno para o mesmo id externo / pedido.</summary>
    DuplicatePayment = 11,

    /// <summary>Não classificável.</summary>
    Unknown = 12
}
