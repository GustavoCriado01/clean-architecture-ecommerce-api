using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Privacy;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class DataPrivacyRequestRepository : IDataPrivacyRequestRepository
{
    private readonly StoreDbContext _db;

    public DataPrivacyRequestRepository(StoreDbContext db)
    {
        _db = db;
    }

    public void Add(DataPrivacyRequest request) => _db.DataPrivacyRequests.Add(request);

    public void Update(DataPrivacyRequest request) => _db.DataPrivacyRequests.Update(request);

    public Task<DataPrivacyRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.DataPrivacyRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<DataPrivacyRequest?> GetPendingByCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
        _db.DataPrivacyRequests.FirstOrDefaultAsync(
            r => r.CustomerId == customerId && r.Status == DataPrivacyRequestStatus.Pending,
            cancellationToken);

    public Task<DataPrivacyRequest?> GetLatestByCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
        _db.DataPrivacyRequests
            .AsNoTracking()
            .Where(r => r.CustomerId == customerId)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<DataPrivacyRequest>> SearchAsync(
        DataPrivacyRequestStatus? status,
        DataPrivacyRequestType? type,
        DateTime? from,
        DateTime? to,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.DataPrivacyRequests.AsNoTracking().AsQueryable();

        if (status is not null) query = query.Where(r => r.Status == status);
        if (type is not null) query = query.Where(r => r.Type == type);
        if (from is not null) query = query.Where(r => r.CreatedAt >= from);
        if (to is not null) query = query.Where(r => r.CreatedAt <= to);

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<DataPrivacyRequest>(items, pagination.Page, pagination.Take, total);
    }
}
