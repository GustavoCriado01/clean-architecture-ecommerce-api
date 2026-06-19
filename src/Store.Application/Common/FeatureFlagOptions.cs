namespace Store.Application.Common;

/// <summary>Configuração das feature flags (ADR-046). Seção <c>FeatureFlags</c>.</summary>
public sealed class FeatureFlagOptions
{
    public const string SectionName = "FeatureFlags";

    /// <summary>TTL do cache em memória das flags (segundos). Curto, para propagar rápido.</summary>
    public int CacheTtlSeconds { get; set; } = 30;
}
