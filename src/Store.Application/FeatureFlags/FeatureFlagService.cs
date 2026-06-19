using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.FeatureFlags.Dtos;
using Store.Domain.Configuration;

namespace Store.Application.FeatureFlags;

/// <summary>
/// Serviço central de feature flags (ADR-046). Singleton com cache curto em memória
/// (snapshot imutável + expiração por TTL). Resolve o repositório (scoped) por demanda
/// via <see cref="IServiceScopeFactory"/>. Cai no default do catálogo quando a flag não
/// existe ou o banco está indisponível — nunca desliga checkout nem liga algo perigoso
/// silenciosamente.
/// </summary>
internal sealed class FeatureFlagService : IFeatureFlagService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<FeatureFlagService> _logger;
    private readonly TimeSpan _ttl;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private volatile Snapshot? _snapshot;

    private sealed record Snapshot(IReadOnlyDictionary<string, FeatureFlag> ByKey, DateTime ExpiresAt);

    public FeatureFlagService(
        IServiceScopeFactory scopeFactory,
        IDateTimeProvider clock,
        IOptions<FeatureFlagOptions> options,
        ILogger<FeatureFlagService> logger)
    {
        _scopeFactory = scopeFactory;
        _clock = clock;
        _logger = logger;
        _ttl = TimeSpan.FromSeconds(Math.Max(1, options.Value.CacheTtlSeconds));
    }

    public async Task<bool> IsEnabledAsync(string key, CancellationToken cancellationToken)
    {
        var snapshot = await GetSnapshotAsync(cancellationToken);
        if (snapshot is not null && snapshot.ByKey.TryGetValue(key, out var flag))
            return flag.IsEnabled;
        // Não existe no banco (ainda não seedada) ou banco indisponível → default seguro.
        return FeatureFlagCatalog.DefaultFor(key);
    }

    public async Task RequireEnabledAsync(string key, string userMessage, CancellationToken cancellationToken)
    {
        if (!await IsEnabledAsync(key, cancellationToken))
            throw new FeatureDisabledException(key, userMessage);
    }

    public async Task<IReadOnlyDictionary<string, bool>> GetPublicFlagsAsync(CancellationToken cancellationToken)
    {
        var snapshot = await GetSnapshotAsync(cancellationToken);
        var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in FeatureFlagCatalog.All.Where(d => d.IsPublic))
        {
            result[def.Key] = snapshot is not null && snapshot.ByKey.TryGetValue(def.Key, out var f)
                ? f.IsEnabled
                : def.DefaultValue;
        }
        return result;
    }

    public async Task<IReadOnlyList<FeatureFlagDto>> ListAsync(CancellationToken cancellationToken)
    {
        var snapshot = await GetSnapshotAsync(cancellationToken, forceFresh: true);
        var map = snapshot?.ByKey ?? new Dictionary<string, FeatureFlag>();
        return map.Values
            .OrderBy(f => f.Category)
            .ThenBy(f => f.Key, StringComparer.OrdinalIgnoreCase)
            .Select(ToDto)
            .ToList();
    }

    public async Task<FeatureFlagDto?> GetAsync(string key, CancellationToken cancellationToken)
    {
        var snapshot = await GetSnapshotAsync(cancellationToken, forceFresh: true);
        return snapshot is not null && snapshot.ByKey.TryGetValue(key, out var f) ? ToDto(f) : null;
    }

    public void InvalidateCache() => _snapshot = null;

    private static FeatureFlagDto ToDto(FeatureFlag f) => new(
        f.Key, f.Name, f.Description, f.Category.ToString(), f.IsEnabled, f.DefaultValue,
        f.IsCritical, f.RequiresReasonToChange, FeatureFlagCatalog.IsImplemented(f.Key),
        f.LastChangedAt, f.LastChangedByAdminUserId, f.LastChangeReason);

    private async Task<Snapshot?> GetSnapshotAsync(CancellationToken cancellationToken, bool forceFresh = false)
    {
        var current = _snapshot;
        if (!forceFresh && current is not null && _clock.UtcNow < current.ExpiresAt)
            return current;

        await _gate.WaitAsync(cancellationToken);
        try
        {
            current = _snapshot;
            if (!forceFresh && current is not null && _clock.UtcNow < current.ExpiresAt)
                return current;

            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IFeatureFlagRepository>();
            var flags = await repo.ListAsync(cancellationToken);
            var map = flags.ToDictionary(f => f.Key, f => f, StringComparer.OrdinalIgnoreCase);
            _snapshot = new Snapshot(map, _clock.UtcNow.Add(_ttl));
            return _snapshot;
        }
        catch (Exception ex)
        {
            // Banco indisponível: mantém o snapshot anterior (mesmo expirado) ou null
            // (chamadores caem no default seguro do catálogo). Nunca propaga aqui.
            _logger.LogWarning(ex, "Falha ao carregar feature flags — usando cache/default seguro.");
            return _snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }
}
