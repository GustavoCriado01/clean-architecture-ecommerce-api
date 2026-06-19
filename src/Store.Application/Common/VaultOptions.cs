namespace Store.Application.Common;

public sealed class VaultOptions
{
    public const string SectionName = "Vault";

    /// <summary>
    /// Identifica a implementação de <c>IPaymentMethodVault</c> a registrar.
    /// Hoje suportamos apenas <c>Fake</c>. Trocar para <c>Stripe</c>/<c>PagarMe</c>/<c>MercadoPago</c>
    /// no futuro é só swap no DI.
    /// </summary>
    public string Provider { get; set; } = "Fake";
}
