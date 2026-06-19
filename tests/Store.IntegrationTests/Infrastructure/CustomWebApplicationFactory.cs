using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Store.Application.Abstractions.Services;
using Store.IntegrationTests.Infrastructure.Fakes;

namespace Store.IntegrationTests.Infrastructure;

public sealed class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string TestJwtIssuer = "Store.Api";
    public const string TestJwtAudience = "Store.Clients";
    public const string TestJwtKey = "integration-test-secret-key-with-64-bytes-for-hs256-deterministic!";

    private readonly PostgresFixture _postgres;
    private readonly string _storageDir;

    public CustomWebApplicationFactory(PostgresFixture postgres)
        : this(postgres, null)
    {
    }

    /// <summary>
    /// <paramref name="envOverrides"/> liga/ajusta configurações lidas no startup
    /// (ex.: rate limiting) por variáveis de ambiente — as únicas que o
    /// ConfigurationManager lê a tempo no Minimal Hosting.
    /// </summary>
    public CustomWebApplicationFactory(PostgresFixture postgres, IDictionary<string, string?>? envOverrides)
    {
        _postgres = postgres;
        _storageDir = Path.Combine(Path.GetTempPath(), "store-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_storageDir);

        // Program.cs (Minimal Hosting) lê builder.Configuration ANTES de builder.Build().
        // ConfigureAppConfiguration da Factory roda dentro do Build(), tarde demais para o registro
        // de HealthCheck Npgsql e do AddInfrastructure que dependem da connection string.
        // Env vars são lidas pelo ConfigurationManager no CreateBuilder, então funcionam.
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _postgres.ConnectionString);
        Environment.SetEnvironmentVariable("Jwt__Issuer", TestJwtIssuer);
        Environment.SetEnvironmentVariable("Jwt__Audience", TestJwtAudience);
        Environment.SetEnvironmentVariable("Jwt__Key", TestJwtKey);
        Environment.SetEnvironmentVariable("Jwt__ExpirationMinutes", "60");
        Environment.SetEnvironmentVariable("Storage__Provider", "Local");
        Environment.SetEnvironmentVariable("Storage__LocalBasePath", _storageDir);
        Environment.SetEnvironmentVariable("Storage__PublicBaseUrl", "http://localhost/test-uploads");
        // Rate limiting desligado por padrão nos testes (muitos logins em sequência).
        // O teste específico de rate limit liga via envOverrides.
        Environment.SetEnvironmentVariable("RateLimiting__Enabled", "false");

        if (envOverrides is not null)
            foreach (var kv in envOverrides)
                Environment.SetEnvironmentVariable(kv.Key, kv.Value);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureServices(services =>
        {
            var zipDescriptors = services.Where(d => d.ServiceType == typeof(IZipCodeService)).ToList();
            foreach (var d in zipDescriptors) services.Remove(d);
            services.AddSingleton<IZipCodeService, FakeZipCodeService>();

            // Sem Worker/Hangfire real nos testes: o dispatcher cria o EmailLog
            // Pending (que é o que validamos) e o enqueue vira no-op.
            var jobClientDescriptors = services
                .Where(d => d.ServiceType == typeof(Hangfire.IBackgroundJobClient))
                .ToList();
            foreach (var d in jobClientDescriptors) services.Remove(d);
            services.AddSingleton<Hangfire.IBackgroundJobClient, Fakes.NoOpBackgroundJobClient>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            try
            {
                if (Directory.Exists(_storageDir))
                    Directory.Delete(_storageDir, recursive: true);
            }
            catch
            {
                // limpeza best-effort
            }
        }
    }
}
