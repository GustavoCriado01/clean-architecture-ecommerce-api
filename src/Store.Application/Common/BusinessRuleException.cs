namespace Store.Application.Common;

/// <summary>
/// Thrown by Application handlers when a business rule is violated in a way
/// that doesn't fit the aggregate's own invariants — typically when the rule
/// involves coordinating multiple aggregates (e.g. "an order can't be
/// prepared until its payment is approved"). The API layer maps this to a
/// 409 Conflict with the supplied message as the problem `detail`.
///
/// <para>
/// <see cref="Code"/> (ADR-044) é um identificador estável e legível por máquina
/// (ex.: <c>confirmation_required</c>, <c>refund_already_pending</c>) que o frontend
/// usa para reagir a casos específicos sem depender do texto da mensagem.
/// </para>
/// </summary>
public sealed class BusinessRuleException : Exception
{
    public string? Code { get; }

    public BusinessRuleException(string message, string? code = null) : base(message) => Code = code;
}
