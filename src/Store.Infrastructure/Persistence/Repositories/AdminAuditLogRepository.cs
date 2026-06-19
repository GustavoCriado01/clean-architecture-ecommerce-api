using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class AdminAuditLogRepository : IAdminAuditLogRepository
{
    private readonly StoreDbContext _db;

    public AdminAuditLogRepository(StoreDbContext db)
    {
        _db = db;
    }

    public void Add(AdminAuditLog log) => _db.AdminAuditLogs.Add(log);

    public Task<AdminAuditLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.AdminAuditLogs.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<PagedResult<AdminAuditLog>> SearchAsync(
        AuditLogFilter filter,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.AdminAuditLogs.AsNoTracking().AsQueryable();

        if (filter.AdminUserId is { } adminUserId)
            query = query.Where(a => a.AdminUserId == adminUserId);
        if (filter.Action is { } action)
            query = query.Where(a => a.Action == action);
        if (filter.EntityType is { } entityType)
            query = query.Where(a => a.EntityType == entityType);
        if (filter.DateFrom is { } from)
            query = query.Where(a => a.CreatedAt >= from);
        if (filter.DateTo is { } to)
            query = query.Where(a => a.CreatedAt <= to);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = $"%{filter.Search.Trim()}%";
            query = query.Where(a =>
                EF.Functions.ILike(a.Description, pattern) ||
                (a.EntityDisplayNameSnapshot != null && EF.Functions.ILike(a.EntityDisplayNameSnapshot, pattern)) ||
                EF.Functions.ILike(a.AdminUserNameSnapshot, pattern));
        }

        var total = await query.LongCountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<AdminAuditLog>(items, pagination.Page, pagination.Take, total);
    }
}
