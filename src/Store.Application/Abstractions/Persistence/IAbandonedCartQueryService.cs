namespace Store.Application.Abstractions.Persistence;

/// <summary>
/// Read-model (consulta especializada) que devolve os carrinhos elegíveis para
/// recuperação. Toda a regra pesada de elegibilidade roda em SQL para evitar
/// N+1 e carregar agregados: carrinho com itens, parado desde antes do
/// <c>cutoff</c>, de cliente com e-mail conhecido e com opt-in de marketing,
/// que ainda não possui registro de recuperação.
/// </summary>
public interface IAbandonedCartQueryService
{
    Task<IReadOnlyList<EligibleAbandonedCart>> GetEligibleAsync(
        DateTime cutoffUtc,
        int batchSize,
        CancellationToken cancellationToken);
}

/// <summary>Carrinho elegível para recuperação, já projetado com o necessário para o e-mail.</summary>
public sealed record EligibleAbandonedCart(
    Guid CartId,
    Guid CustomerId,
    string CustomerName,
    string Email,
    IReadOnlyList<EligibleAbandonedCartItem> Items);

public sealed record EligibleAbandonedCartItem(
    Guid ProductId,
    string ProductName,
    int Quantity,
    decimal UnitAmount,
    string Currency,
    string? ImageUrl);
