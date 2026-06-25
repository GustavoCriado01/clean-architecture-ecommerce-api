using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Invoices;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class OrderInvoiceRepository : IOrderInvoiceRepository
{
    private readonly StoreDbContext _db;

    public OrderInvoiceRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<OrderInvoice?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.OrderInvoices.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public Task<OrderInvoice?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken) =>
        _db.OrderInvoices.FirstOrDefaultAsync(i => i.OrderId == orderId && !i.IsDeleted, cancellationToken);

    public Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        _db.OrderInvoices.AnyAsync(i => i.OrderId == orderId && !i.IsDeleted, cancellationToken);

    public Task<bool> HasValidInvoiceAsync(Guid orderId, CancellationToken cancellationToken) =>
        _db.OrderInvoices.AnyAsync(
            i => i.OrderId == orderId && !i.IsDeleted && !i.IsCancelled, cancellationToken);

    public async Task<PagedResult<OrderInvoiceListItem>> SearchAsync(
        InvoiceFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query =
            from inv in _db.OrderInvoices.AsNoTracking().Where(i => !i.IsDeleted)
            join o in _db.Orders.AsNoTracking() on inv.OrderId equals o.Id
            join c in _db.Customers.AsNoTracking() on o.CustomerId equals c.Id
            select new { inv, o.OrderNumber, o.CustomerId, CustomerName = c.Name };

        if (!string.IsNullOrWhiteSpace(filters.InvoiceNumber))
        {
            var pattern = $"%{filters.InvoiceNumber.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.inv.InvoiceNumber, pattern));
        }

        if (!string.IsNullOrWhiteSpace(filters.InvoiceKey))
        {
            var pattern = $"%{filters.InvoiceKey.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.inv.InvoiceKey, pattern));
        }

        if (!string.IsNullOrWhiteSpace(filters.OrderNumber))
        {
            var pattern = $"%{filters.OrderNumber.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.OrderNumber, pattern));
        }

        if (!string.IsNullOrWhiteSpace(filters.CustomerTerm))
        {
            var pattern = $"%{filters.CustomerTerm.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.CustomerName, pattern));
        }

        if (filters.IsCancelled.HasValue)
            query = query.Where(x => x.inv.IsCancelled == filters.IsCancelled.Value);

        if (filters.DateFrom.HasValue)
            query = query.Where(x => x.inv.CreatedAt >= filters.DateFrom.Value);

        if (filters.DateTo.HasValue)
            query = query.Where(x => x.inv.CreatedAt <= filters.DateTo.Value);

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.inv.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .Select(x => new OrderInvoiceListItem(
                x.inv.Id,
                x.inv.OrderId,
                x.OrderNumber,
                x.CustomerId,
                x.CustomerName,
                x.inv.InvoiceNumber,
                x.inv.InvoiceKey,
                x.inv.IsCancelled,
                x.inv.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<OrderInvoiceListItem>(items, pagination.Page, pagination.Take, total);
    }

    public void Add(OrderInvoice invoice) => _db.OrderInvoices.Add(invoice);

    public void Update(OrderInvoice invoice) => _db.OrderInvoices.Update(invoice);
}
