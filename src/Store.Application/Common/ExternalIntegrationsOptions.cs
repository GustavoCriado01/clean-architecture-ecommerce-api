namespace Store.Application.Common;

/// <summary>
/// Resiliência das integrações externas (ADR-039): timeout, retry com backoff
/// exponencial + jitter, circuit breaker e fallback, configuráveis por integração.
/// Seção "ExternalIntegrations". NÃO confundir com <see cref="ResilienceOptions"/>
/// (seção "Resilience"), que trata da resiliência OPERACIONAL do fluxo de pedido.
/// </summary>
public sealed class ExternalIntegrationsOptions
{
    public const string SectionName = "ExternalIntegrations";

    /// <summary>Cálculo de frete no checkout — timeout curto + fallback estimado.</summary>
    public ShippingQuoteResilienceOptions ShippingQuote { get; set; } = new()
    {
        TimeoutSeconds = 3,
        RetryCount = 1,
        BackoffBaseMs = 200,
        CircuitBreaker = new CircuitBreakerOptions { Enabled = true },
    };

    /// <summary>Criação de envio pós-pagamento — sem fallback; falha gera issue/retry.</summary>
    public ResiliencePolicyOptions ShipmentCreation { get; set; } = new()
    {
        TimeoutSeconds = 10,
        RetryCount = 3,
        BackoffBaseMs = 500,
        CircuitBreaker = new CircuitBreakerOptions { Enabled = true },
    };

    /// <summary>Cobrança — retry só com idempotência; timeout vira reconciliação.</summary>
    public PaymentResilienceOptions Payment { get; set; } = new()
    {
        TimeoutSeconds = 10,
        RetryCount = 1,
        BackoffBaseMs = 500,
    };

    /// <summary>Estorno — retry com backoff; timeout mantém pendente.</summary>
    public ResiliencePolicyOptions Refund { get; set; } = new()
    {
        TimeoutSeconds = 10,
        RetryCount = 3,
        BackoffBaseMs = 500,
    };

    public ResiliencePolicyOptions Email { get; set; } = new()
    {
        TimeoutSeconds = 10,
        RetryCount = 3,
        BackoffBaseMs = 500,
    };

    public ResiliencePolicyOptions Storage { get; set; } = new()
    {
        TimeoutSeconds = 15,
        RetryCount = 2,
        BackoffBaseMs = 500,
    };

    public ResiliencePolicyOptions ZipCode { get; set; } = new()
    {
        TimeoutSeconds = 3,
        RetryCount = 1,
        BackoffBaseMs = 200,
    };
}

/// <summary>Política base de resiliência de uma integração.</summary>
public class ResiliencePolicyOptions
{
    /// <summary>Timeout TOTAL da operação (todas as tentativas). Mínimo efetivo 1s.</summary>
    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>Número de re-tentativas (além da 1ª). 0 = sem retry.</summary>
    public int RetryCount { get; set; } = 1;

    /// <summary>Base do backoff exponencial (ms). Jitter é aplicado automaticamente.</summary>
    public int BackoffBaseMs { get; set; } = 500;

    public CircuitBreakerOptions CircuitBreaker { get; set; } = new();

    /// <summary>Saneamento: garante valores mínimos seguros (defaults, nunca inseguros).</summary>
    public void Normalize()
    {
        if (TimeoutSeconds < 1) TimeoutSeconds = 1;
        if (RetryCount < 0) RetryCount = 0;
        if (BackoffBaseMs < 0) BackoffBaseMs = 0;
        CircuitBreaker ??= new CircuitBreakerOptions();
    }
}

public sealed class CircuitBreakerOptions
{
    public bool Enabled { get; set; }
    public int MinimumThroughput { get; set; } = 10;
    public double FailureRatio { get; set; } = 0.5;
    public int SamplingDurationSeconds { get; set; } = 30;
    public int BreakDurationSeconds { get; set; } = 15;
}

/// <summary>Cálculo de frete: política + fallback por valor estimado.</summary>
public sealed class ShippingQuoteResilienceOptions : ResiliencePolicyOptions
{
    public ShippingFallbackOptions Fallback { get; set; } = new();
}

public sealed class ShippingFallbackOptions
{
    public bool Enabled { get; set; } = true;
    public int EstimatedShippingCostInCents { get; set; } = 1990;
    public int EstimatedDeliveryDays { get; set; } = 7;
    public string ServiceName { get; set; } = "Frete estimado";
    public string Message { get; set; } = "Valor estimado. O prazo poderá ser confirmado após o processamento.";

    /// <summary>Custo estimado como decimal (a partir dos centavos configurados).</summary>
    public decimal EstimatedCost => EstimatedShippingCostInCents / 100m;
}

/// <summary>Pagamento: política + exigência de idempotência para retry.</summary>
public sealed class PaymentResilienceOptions : ResiliencePolicyOptions
{
    public bool RequireIdempotencyKey { get; set; } = true;
}
