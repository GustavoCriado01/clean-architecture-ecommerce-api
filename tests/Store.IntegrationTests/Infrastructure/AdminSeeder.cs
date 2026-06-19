using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Domain.Admin;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Persistence;

namespace Store.IntegrationTests.Infrastructure;

/// <summary>
/// Semeia/limpa usuários admin direto no banco para os testes de integração
/// (a tabela AdminUsers não tem seed automático sob teste).
/// </summary>
public static class AdminSeeder
{
    public static async Task<(Guid Id, string Email)> SeedAsync(
        WebApplicationFactory<Program> factory,
        AdminRole role,
        bool active = true,
        string password = "Secret123!",
        bool mustChange = false,
        string? email = null)
    {
        using var scope = factory.Services.CreateScope();
        var admins = scope.ServiceProvider.GetRequiredService<IAdminUserRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var mail = email ?? $"admin-{Guid.NewGuid():N}@example.com";
        var admin = new AdminUser($"Admin {role}", new Email(mail), role);

        var hash = hasher.Hash(password);
        if (mustChange) admin.SetTemporaryPassword(hash);
        else admin.ChangePassword(hash);
        if (!active) admin.Deactivate();

        admins.Add(admin);
        await unitOfWork.SaveChangesAsync(default);
        return (admin.Id, mail);
    }

    /// <summary>
    /// Remove TODOS os usuários admin. Seguro porque os testes de integração rodam
    /// em uma única coleção (sem paralelismo). Use no início de testes que dependem
    /// da contagem de Administradores ativos.
    /// </summary>
    public static async Task ClearAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        await db.AdminUsers.ExecuteDeleteAsync();
    }
}
