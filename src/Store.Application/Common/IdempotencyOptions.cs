namespace Store.Application.Common;

/// <summary>
/// Configuração da idempotência de requisição (seção "Idempotency") — ADR-040.
/// </summary>
public sealed class IdempotencyOptions
{
    public const string SectionName = "Idempotency";

    /// <summary>TTL (horas) de um <c>IdempotencyRecord</c> antes de poder ser limpo. Default 48h.</summary>
    public int TtlHours { get; set; } = 48;

    public TimeSpan Ttl => TimeSpan.FromHours(TtlHours <= 0 ? 48 : TtlHours);
}
