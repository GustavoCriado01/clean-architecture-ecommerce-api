using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Domain.Admin;
using Store.Domain.ValueObjects;

namespace Store.Api.Auth;

/// <summary>
/// Seed idempotente do Administrador inicial na tabela <c>AdminUsers</c> (identidade
/// SEPARADA do cliente da loja). Roda uma vez no startup; só atua quando
/// <c>Auth:AdminSeed:Enabled=true</c> e Email + Password estão definidos.
///
/// A senha do seed é a credencial DO OPERADOR (config/env/Key Vault), então é
/// definitiva — não força troca no primeiro acesso. Se o admin já existe, reseta a
/// senha para manter a credencial registrada como fonte de verdade e garante role
/// Administrator ativa.
/// </summary>
internal sealed class AdminSeedHostedService : IHostedService
{
    private readonly IServiceProvider _services;
    private readonly AdminSeedOptions _options;
    private readonly ILogger<AdminSeedHostedService> _logger;

    public AdminSeedHostedService(
        IServiceProvider services,
        IOptions<AdminSeedOptions> options,
        ILogger<AdminSeedHostedService> logger)
    {
        _services = services;
        _options = options.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogDebug("Admin seed disabled via Auth:AdminSeed:Enabled=false.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_options.Email) || string.IsNullOrWhiteSpace(_options.Password))
        {
            _logger.LogWarning("Admin seed enabled but Email/Password not provided. Skipping.");
            return;
        }

        await using var scope = _services.CreateAsyncScope();
        var admins = scope.ServiceProvider.GetRequiredService<IAdminUserRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var email = new Email(_options.Email!);
        var existing = await admins.GetByEmailAsync(email.Value, cancellationToken);

        if (existing is null)
        {
            var admin = new AdminUser(_options.Name, email, AdminRole.Administrator);
            admin.ChangePassword(hasher.Hash(_options.Password!));
            admins.Add(admin);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Admin seed: created {Email}.", email.Value);
            return;
        }

        existing.ChangeRole(AdminRole.Administrator);
        existing.Activate();
        existing.ChangePassword(hasher.Hash(_options.Password!));
        admins.Update(existing);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "Admin seed: refreshed credentials for {Email} (Administrator, active).", email.Value);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
