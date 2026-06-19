namespace Store.Application.FeatureFlags;

/// <summary>
/// Garante que as flags conhecidas do <see cref="FeatureFlagCatalog"/> existam no banco
/// (ADR-046). Idempotente: cria as ausentes com o default e sincroniza metadados de
/// catálogo das existentes SEM tocar no valor operacional definido pelo Admin.
/// </summary>
public interface IFeatureFlagSeeder
{
    Task SeedAsync(CancellationToken cancellationToken);
}
