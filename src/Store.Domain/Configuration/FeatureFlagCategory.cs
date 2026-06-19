namespace Store.Domain.Configuration;

/// <summary>Agrupamento das feature flags operacionais (ADR-046) para a tela do Admin.</summary>
public enum FeatureFlagCategory
{
    Payments = 1,
    Shipping = 2,
    Emails = 3,
    Jobs = 4,
    Store = 5,
}
