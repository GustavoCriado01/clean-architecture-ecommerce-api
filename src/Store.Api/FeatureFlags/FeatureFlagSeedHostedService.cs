using Store.Application.FeatureFlags;

namespace Store.Api.FeatureFlags;

/// <summary>
/// Garante (idempotente) que as feature flags do catálogo existam no banco no startup
/// (ADR-046). Tolerante a falha: se o banco ainda não estiver pronto, apenas loga — o
/// serviço de flags cai no default seguro do catálogo até o próximo seed/leitura.
/// </summary>
internal sealed class FeatureFlagSeedHostedService : IHostedService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<FeatureFlagSeedHostedService> _logger;

    public FeatureFlagSeedHostedService(IServiceProvider services, ILogger<FeatureFlagSeedHostedService> logger)
    {
        _services = services;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _services.CreateAsyncScope();
            var seeder = scope.ServiceProvider.GetRequiredService<IFeatureFlagSeeder>();
            await seeder.SeedAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Feature flag seed falhou no startup — usando defaults do catálogo.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
