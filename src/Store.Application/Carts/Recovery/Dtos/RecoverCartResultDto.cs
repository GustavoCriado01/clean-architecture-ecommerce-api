using Store.Application.Carts.Dtos;

namespace Store.Application.Carts.Recovery.Dtos;

/// <summary>
/// Resultado da tentativa de recuperar um carrinho via token. Evita
/// exceção-como-fluxo e permite ao storefront mostrar mensagens amigáveis
/// distintas para token inválido e expirado, sem vazar dados.
/// </summary>
public sealed record RecoverCartResultDto(RecoverCartOutcome Outcome, CartDto? Cart)
{
    public static RecoverCartResultDto Invalid { get; } = new(RecoverCartOutcome.Invalid, null);
    public static RecoverCartResultDto Expired { get; } = new(RecoverCartOutcome.Expired, null);
    public static RecoverCartResultDto Valid(CartDto cart) => new(RecoverCartOutcome.Valid, cart);
}

public enum RecoverCartOutcome
{
    Valid = 0,
    Invalid = 1,
    Expired = 2,
}
