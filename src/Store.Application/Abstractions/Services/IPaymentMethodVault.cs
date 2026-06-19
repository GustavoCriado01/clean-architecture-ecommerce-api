using Store.Domain.ValueObjects;

namespace Store.Application.Abstractions.Services;

/// <summary>
/// Cofre lógico de cartões. Abstrai onde mora o dado sensível: no MVP
/// (<c>FakeAliasVault</c>) o PAN é descartado e geramos um alias local.
/// Em produção real, troca-se a implementação por <c>StripeVault</c>,
/// <c>PagarMeVault</c>, etc. sem mexer em domínio/frontend/UX (ver ADR-020).
///
/// <para>
/// <b>O PAN entra apenas no parâmetro <see cref="CardRegistration.CardNumber"/></b>
/// e sai de escopo logo após <see cref="RegisterCardAsync"/>. Implementações
/// <b>NUNCA</b> devem persistir, logar ou retornar PAN/CVV.
/// </para>
/// </summary>
public interface IPaymentMethodVault
{
    Task<VaultRegistrationResult> RegisterCardAsync(
        CardRegistration card,
        CancellationToken cancellationToken);

    /// <summary>
    /// Cobra usando o alias tokenizado. <paramref name="idempotencyKey"/> (ADR-039)
    /// impede cobrança duplicada em retries. Falhas transitórias/timeout devem ser
    /// lançadas como exceção transitória; recusa definitiva volta como dado.
    /// </summary>
    Task<VaultChargeResult> ChargeAsync(
        string aliasToken,
        string cvv,
        Money amount,
        string idempotencyKey,
        CancellationToken cancellationToken);
}

/// <summary>
/// Input do <see cref="IPaymentMethodVault.RegisterCardAsync"/>. Vive apenas
/// durante o request — não é persistido, não é logado.
/// </summary>
public sealed record CardRegistration(
    string CardNumber,
    string CardholderName,
    int ExpirationMonth,
    int ExpirationYear);

/// <summary>
/// Resultado do registro no vault. Tudo aqui é seguro para persistir.
/// </summary>
public sealed record VaultRegistrationResult(
    string AliasToken,
    string Brand,
    string Last4Digits);

public sealed record VaultChargeResult(
    bool Approved,
    string? RefusalReason);
