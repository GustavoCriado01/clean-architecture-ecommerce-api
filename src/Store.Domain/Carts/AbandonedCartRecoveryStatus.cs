namespace Store.Domain.Carts;

/// <summary>
/// Ciclo de vida de uma tentativa de recuperação de carrinho abandonado.
/// Fluxo feliz: Pending → Sent → Clicked → Recovered. Terminais alternativos:
/// Expired (token venceu sem conversão), Skipped (descartado por regra) e
/// Failed (falha no enfileiramento/envio do e-mail).
/// </summary>
public enum AbandonedCartRecoveryStatus
{
    Pending = 0,
    Sent = 1,
    Clicked = 2,
    Recovered = 3,
    Expired = 4,
    Skipped = 5,
    Failed = 6,
}
