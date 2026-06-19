namespace Store.Infrastructure.Options;

public enum FakeShippingMode
{
    /// <summary>Criação e cancelamento sempre bem-sucedidos (default).</summary>
    AlwaysSucceed,
    /// <summary>Criação sempre falha (simula provider fora do ar / recusa).</summary>
    CreationFails,
    /// <summary>Cancelamento sempre falha.</summary>
    CancelFails,
    /// <summary>Criação lança erro transitório (ADR-039) — exercita retry/backoff da pipeline.</summary>
    CreationTransient,
    /// <summary>Resultado aleatório (testes de resiliência manuais).</summary>
    Random,
}

/// <summary>
/// Configuração do provider logístico fake (seção "ShippingProvider") — ADR-035.
/// Permite simular falhas de criação/cancelamento de frete para exercitar a
/// resiliência operacional em dev/QA.
/// </summary>
public sealed class ShippingProviderOptions
{
    public const string SectionName = "ShippingProvider";

    public FakeShippingMode Mode { get; set; } = FakeShippingMode.AlwaysSucceed;
}
