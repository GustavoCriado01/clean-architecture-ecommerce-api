using Store.Application.FeatureFlags.Dtos;

namespace Store.Application.FeatureFlags;

/// <summary>
/// Serviço central de feature flags (ADR-046). Lê com cache curto em memória e cai no
/// default seguro do catálogo quando a flag não existe no banco ou o banco falha.
/// </summary>
public interface IFeatureFlagService
{
    /// <summary>Estado atual da flag (cacheado). Default do catálogo quando ausente/erro.</summary>
    Task<bool> IsEnabledAsync(string key, CancellationToken cancellationToken);

    /// <summary>
    /// Garante que a flag esteja LIGADA; senão lança <see cref="Store.Application.Common.FeatureDisabledException"/>
    /// com a mensagem amigável (kill switch intencional, não erro técnico).
    /// </summary>
    Task RequireEnabledAsync(string key, string userMessage, CancellationToken cancellationToken);

    /// <summary>Snapshot apenas das flags PÚBLICAS (para a Store) — chave → habilitada.</summary>
    Task<IReadOnlyDictionary<string, bool>> GetPublicFlagsAsync(CancellationToken cancellationToken);

    /// <summary>Lista completa para o Admin (catálogo + estado persistido).</summary>
    Task<IReadOnlyList<FeatureFlagDto>> ListAsync(CancellationToken cancellationToken);

    Task<FeatureFlagDto?> GetAsync(string key, CancellationToken cancellationToken);

    /// <summary>Invalida o cache (chamado após alterar uma flag).</summary>
    void InvalidateCache();
}
