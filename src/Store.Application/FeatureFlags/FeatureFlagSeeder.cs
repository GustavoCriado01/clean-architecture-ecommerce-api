using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Configuration;

namespace Store.Application.FeatureFlags;

internal sealed class FeatureFlagSeeder : IFeatureFlagSeeder
{
    private readonly IFeatureFlagRepository _flags;
    private readonly IFeatureFlagService _service;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<FeatureFlagSeeder> _logger;

    public FeatureFlagSeeder(
        IFeatureFlagRepository flags,
        IFeatureFlagService service,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ILogger<FeatureFlagSeeder> logger)
    {
        _flags = flags;
        _service = service;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var existing = (await _flags.ListAsync(cancellationToken))
            .ToDictionary(f => f.Key, StringComparer.OrdinalIgnoreCase);

        var now = _clock.UtcNow;
        var created = 0;

        foreach (var def in FeatureFlagCatalog.All)
        {
            if (existing.TryGetValue(def.Key, out var flag))
            {
                // Mantém o valor operacional; só atualiza metadados de catálogo.
                flag.SyncCatalog(def.Name, def.Description, def.Category, def.DefaultValue,
                    def.IsCritical, def.RequiresReasonToChange, now);
                _flags.Update(flag);
            }
            else
            {
                _flags.Add(new FeatureFlag(def.Key, def.Name, def.Description, def.Category,
                    def.DefaultValue, def.IsCritical, def.RequiresReasonToChange, now));
                created++;
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _service.InvalidateCache();
        if (created > 0)
            _logger.LogInformation("Feature flags seedadas: {Created} criadas.", created);
    }
}
