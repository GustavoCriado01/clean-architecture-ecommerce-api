using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Admin;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class AdminAccessLogRepository : IAdminAccessLogRepository
{
    private readonly StoreDbContext _db;

    public AdminAccessLogRepository(StoreDbContext db)
    {
        _db = db;
    }

    public void Add(AdminAccessLog log) => _db.AdminAccessLogs.Add(log);

    public async Task<PagedResult<AdminAccessLog>> SearchAsync(
        AdminAccessLogFilter filter,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.AdminAccessLogs.AsNoTracking().AsQueryable();

        if (filter.Event is { } ev)
            query = query.Where(a => a.Event == ev);
        if (filter.AdminUserId is { } adminUserId)
            query = query.Where(a => a.AdminUserId == adminUserId);
        if (filter.DateFrom is { } from)
            query = query.Where(a => a.CreatedAt >= from);
        if (filter.DateTo is { } to)
            query = query.Where(a => a.CreatedAt <= to);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = $"%{filter.Search.Trim()}%";
            query = query.Where(a =>
                (a.EmailAttempted != null && EF.Functions.ILike(a.EmailAttempted, pattern)) ||
                (a.IpAddress != null && EF.Functions.ILike(a.IpAddress, pattern)) ||
                (a.ReasonCode != null && EF.Functions.ILike(a.ReasonCode, pattern)));
        }

        var total = await query.LongCountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<AdminAccessLog>(items, pagination.Page, pagination.Take, total);
    }
}
