using Store.Application.Abstractions.Persistence;

namespace Store.Infrastructure.Persistence;

internal sealed class UnitOfWork : IUnitOfWork
{
    private readonly StoreDbContext _db;

    public UnitOfWork(StoreDbContext db)
    {
        _db = db;
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) =>
        _db.SaveChangesAsync(cancellationToken);
}
