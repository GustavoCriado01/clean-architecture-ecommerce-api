namespace Store.Application.Carts.Commands;

/// <summary>Item de entrada para sincronização/substituição de carrinho.</summary>
public sealed record CartItemInput(Guid ProductId, int Quantity);
