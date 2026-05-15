using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Storage;

internal sealed class LocalStorageHealthCheck : IHealthCheck
{
    private readonly StorageOptions _options;

    public LocalStorageHealthCheck(IOptions<StorageOptions> options)
    {
        _options = options.Value;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (_options.Provider != StorageProvider.Local)
            return Task.FromResult(HealthCheckResult.Healthy("Storage provider not local; skipping local check."));

        try
        {
            var fullPath = Path.GetFullPath(_options.LocalBasePath);
            Directory.CreateDirectory(fullPath);

            var probePath = Path.Combine(fullPath, $".healthcheck-{Guid.NewGuid():N}");
            File.WriteAllText(probePath, "ok");
            File.Delete(probePath);

            return Task.FromResult(HealthCheckResult.Healthy($"Local storage gravável em '{fullPath}'."));
        }
        catch (Exception ex)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("Local storage não gravável.", ex));
        }
    }
}
