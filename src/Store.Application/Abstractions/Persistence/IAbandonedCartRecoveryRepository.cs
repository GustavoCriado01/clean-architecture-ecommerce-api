using Store.Domain.Carts;

namespace Store.Application.Abstractions.Persistence;

public interface IAbandonedCartRecoveryRepository
{
    void Add(AbandonedCartRecovery recovery);
    void Update(AbandonedCartRecovery recovery);

    /// <summary>Recuperação encontrada pelo hash do token (link de recuperação).</summary>
    Task<AbandonedCartRecovery?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// Recuperação <b>ativa</b> (não terminal: Pending/Sent/Clicked) de um
    /// carrinho. Usada para marcar conversão quando o pedido é criado.
    /// </summary>
    Task<AbandonedCartRecovery?> GetActiveByCartIdAsync(Guid cartId, CancellationToken cancellationToken);

    /// <summary>Indica se o carrinho já possui qualquer registro de recuperação.</summary>
    Task<bool> ExistsForCartAsync(Guid cartId, CancellationToken cancellationToken);
}
