using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Admin;
using EmailValueObject = Store.Domain.ValueObjects.Email;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class AdminUserRepository : IAdminUserRepository
{
    private readonly StoreDbContext _db;

    public AdminUserRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<AdminUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.AdminUsers
            .Include(a => a.BackupCodes) // necessário p/ validar códigos de backup do 2FA
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<AdminUser?> GetByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var target = new EmailValueObject(email);
        return _db.AdminUsers.FirstOrDefaultAsync(a => a.Email == target, cancellationToken);
    }

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var target = new EmailValueObject(email);
        return _db.AdminUsers.AnyAsync(a => a.Email == target, cancellationToken);
    }

    public async Task<IReadOnlyList<AdminUser>> ListAsync(CancellationToken cancellationToken) =>
        await _db.AdminUsers
            .OrderBy(a => a.Name)
            .ToListAsync(cancellationToken);

    public Task<int> CountActiveAdministratorsAsync(CancellationToken cancellationToken) =>
        _db.AdminUsers.CountAsync(
            a => a.Role == AdminRole.Administrator && a.IsActive,
            cancellationToken);

    public void Add(AdminUser adminUser) => _db.AdminUsers.Add(adminUser);

    public void Update(AdminUser adminUser) => _db.AdminUsers.Update(adminUser);
}
