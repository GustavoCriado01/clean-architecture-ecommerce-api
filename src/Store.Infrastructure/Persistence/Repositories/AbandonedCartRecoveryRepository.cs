using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Carts;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class AbandonedCartRecoveryRepository : IAbandonedCartRecoveryRepository
{
    private static readonly AbandonedCartRecoveryStatus[] ActiveStatuses =
    {
        AbandonedCartRecoveryStatus.Pending,
        AbandonedCartRecoveryStatus.Sent,
        AbandonedCartRecoveryStatus.Clicked,
    };

    private readonly StoreDbContext _db;

    public AbandonedCartRecoveryRepository(StoreDbContext db)
    {
        _db = db;
    }

    public void Add(AbandonedCartRecovery recovery) => _db.AbandonedCartRecoveries.Add(recovery);

    public void Update(AbandonedCartRecovery recovery) => _db.AbandonedCartRecoveries.Update(recovery);

    public Task<AbandonedCartRecovery?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        _db.AbandonedCartRecoveries.FirstOrDefaultAsync(r => r.TokenHash == tokenHash, cancellationToken);

    public Task<AbandonedCartRecovery?> GetActiveByCartIdAsync(Guid cartId, CancellationToken cancellationToken) =>
        _db.AbandonedCartRecoveries
            .FirstOrDefaultAsync(r => r.CartId == cartId && ActiveStatuses.Contains(r.Status), cancellationToken);

    public Task<bool> ExistsForCartAsync(Guid cartId, CancellationToken cancellationToken) =>
        _db.AbandonedCartRecoveries.AnyAsync(r => r.CartId == cartId, cancellationToken);
}
