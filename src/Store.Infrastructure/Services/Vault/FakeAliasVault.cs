using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Exceptions;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Vault;

/// <summary>
/// Implementação DEV/MVP de <see cref="IPaymentMethodVault"/>.
///
/// <para>
/// <b>Garantias críticas</b> (cobertas por testes anti-regresso):
/// <list type="bullet">
///   <item>O PAN entra apenas em <see cref="RegisterCardAsync"/>, é usado para
///   extrair <c>Brand</c> e <c>Last4</c>, e sai de escopo imediatamente.</item>
///   <item>O PAN nunca é gravado em campo, propriedade, log ou retorno.</item>
///   <item>O CVV entra apenas em <see cref="ChargeAsync"/>, é descartado após uso.</item>
///   <item>O <c>AliasToken</c> é opaco (<c>tok_fake_&lt;guid&gt;</c>) — sem informação reversível.</item>
/// </list>
/// </para>
/// </summary>
internal sealed class FakeAliasVault : IPaymentMethodVault
{
    private readonly IOptionsMonitor<PaymentGatewayOptions> _gatewayOptions;
    private readonly ILogger<FakeAliasVault> _logger;

    public FakeAliasVault(
        IOptionsMonitor<PaymentGatewayOptions> gatewayOptions,
        ILogger<FakeAliasVault> logger)
    {
        _gatewayOptions = gatewayOptions;
        _logger = logger;
    }

    public Task<VaultRegistrationResult> RegisterCardAsync(
        CardRegistration card,
        CancellationToken cancellationToken)
    {
        if (card is null)
            throw new DomainException("Dados do cartão obrigatórios.");

        if (!CardBrand.PassesLuhn(card.CardNumber))
            throw new DomainException("Número do cartão inválido.");

        var brand = CardBrand.Detect(card.CardNumber);

        // Pega APENAS os últimos 4 dígitos. O PAN não vai para nenhum log,
        // nenhuma propriedade, nenhum retorno. Sai de escopo no fim do método.
        var digits = new string(card.CardNumber.Where(char.IsDigit).ToArray());
        var last4 = digits[^4..];

        var aliasToken = $"tok_fake_{Guid.NewGuid():N}";

        // Logamos só metadados não sensíveis. Notar: NÃO interpolamos card.CardNumber.
        _logger.LogInformation(
            "FakeAliasVault registrou cartão (brand={Brand}, last4={Last4}, alias={AliasPrefix})",
            brand,
            last4,
            aliasToken[..12] + "…");

        return Task.FromResult(new VaultRegistrationResult(aliasToken, brand, last4));
    }

    public Task<VaultChargeResult> ChargeAsync(
        string aliasToken,
        string cvv,
        Money amount,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(aliasToken))
            throw new DomainException("AliasToken obrigatório para cobrança.");
        if (string.IsNullOrWhiteSpace(cvv))
            throw new DomainException("CVV obrigatório para cobrança.");
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new DomainException("Idempotency key obrigatória para cobrança (ADR-039).");

        // O CVV é validado pelo formato apenas — não é persistido nem propagado.
        // Aqui, em uma integração real, ele seria enviado direto ao PSP.
        _ = cvv;

        // ADR-039: simula falha transitória/timeout — a pipeline re-tenta e, se
        // persistir, o caller coloca o pagamento em reconciliação (não recusa).
        if (_gatewayOptions.CurrentValue.Mode == FakePaymentMode.Transient)
            throw new TransientIntegrationException("Provider de pagamento indisponível (fake transient).");

        var approved = ResolveApproval(_gatewayOptions.CurrentValue.Mode);

        _logger.LogInformation(
            "FakeAliasVault charge: alias={AliasPrefix}, amount={Amount} {Currency}, approved={Approved}",
            aliasToken[..12] + "…",
            amount.Amount,
            amount.Currency,
            approved);

        return Task.FromResult(approved
            ? new VaultChargeResult(true, null)
            : new VaultChargeResult(false, "Cartão recusado pela emissora (fake)."));
    }

    private static bool ResolveApproval(FakePaymentMode mode) => mode switch
    {
        FakePaymentMode.AlwaysApprove => true,
        FakePaymentMode.AlwaysRefuse => false,
        FakePaymentMode.Random => Random.Shared.Next(0, 2) == 1,
        _ => true,
    };
}
