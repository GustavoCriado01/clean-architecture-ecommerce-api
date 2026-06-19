using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Orders;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class OrderRepository : IOrderRepository
{
    private readonly StoreDbContext _db;

    public OrderRepository(StoreDbContext db)
    {
        _db = db;
    }

    // FindAsync (não FirstOrDefaultAsync): além de consultar o banco, encontra
    // a entidade rastreada ainda não persistida. Isso é essencial para os
    // handlers de OrderCreatedDomainEvent, que rodam ANTES do flush do
    // UnitOfWork — uma query SQL não enxergaria o pedido recém-criado. Items é
    // owned (OwnsMany), então é carregado junto em ambos os casos.
    public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Orders.FindAsync(new object?[] { id }, cancellationToken).AsTask();

    public Task<Order?> GetByOrderNumberAsync(string orderNumber, CancellationToken cancellationToken) =>
        _db.Orders.FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, cancellationToken);

    public Task<bool> ExistsByOrderNumberAsync(string orderNumber, CancellationToken cancellationToken) =>
        _db.Orders.AnyAsync(o => o.OrderNumber == orderNumber, cancellationToken);

    public async Task<PagedResult<Order>> ListByCustomerAsync(
        Guid customerId,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.Orders.Where(o => o.CustomerId == customerId);
        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<Order>(items, pagination.Page, pagination.Take, total);
    }

    public async Task<PagedResult<Order>> SearchAsync(
        OrderFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.Orders.AsQueryable();

        if (filters.Status.HasValue)
            query = query.Where(o => o.Status == filters.Status.Value);

        if (filters.CustomerId.HasValue)
            query = query.Where(o => o.CustomerId == filters.CustomerId.Value);

        if (!string.IsNullOrWhiteSpace(filters.OrderNumber))
        {
            var pattern = $"%{filters.OrderNumber.Trim()}%";
            query = query.Where(o => EF.Functions.ILike(o.OrderNumber, pattern));
        }

        if (filters.DateFrom.HasValue)
        {
            var from = DateTime.SpecifyKind(filters.DateFrom.Value, DateTimeKind.Utc);
            query = query.Where(o => o.CreatedAt >= from);
        }

        if (filters.DateTo.HasValue)
        {
            // DateTo is inclusive end-of-day from the API contract.
            var to = DateTime.SpecifyKind(filters.DateTo.Value, DateTimeKind.Utc);
            query = query.Where(o => o.CreatedAt <= to);
        }

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<Order>(items, pagination.Page, pagination.Take, total);
    }

    public async Task<IReadOnlyList<Order>> GetExpirableAwaitingPaymentAsync(
        DateTime cutoff, int batchSize, CancellationToken cancellationToken)
    {
        var utcCutoff = DateTime.SpecifyKind(cutoff, DateTimeKind.Utc);
        return await _db.Orders
            .Where(o => o.Status == OrderStatus.AwaitingPayment && o.CreatedAt < utcCutoff)
            .OrderBy(o => o.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Order>> GetStuckAsync(
        DateTime cutoff, int batchSize, CancellationToken cancellationToken)
    {
        var utcCutoff = DateTime.SpecifyKind(cutoff, DateTimeKind.Utc);
        var intermediate = new[]
        {
            OrderStatus.Paid, OrderStatus.Preparing, OrderStatus.AwaitingInvoice, OrderStatus.InvoiceIssued,
        };

        // "Preso" = última transição de status (max CreatedAt no histórico) anterior
        // ao cutoff. Sem histórico, cai no CreatedAt do próprio pedido. Usamos uma
        // subconsulta correlacionada (Max nullable + COALESCE) em vez de um group-join
        // com DefaultIfEmpty porque o EF Core 8 não traduz a projeção condicional
        // sobre o lado direito de um left join agrupado.
        var query =
            from o in _db.Orders
            where intermediate.Contains(o.Status)
            let lastChangeAt = _db.OrderStatusHistory
                .Where(h => h.OrderId == o.Id)
                .Max(h => (DateTime?)h.CreatedAt)
            where (lastChangeAt ?? o.CreatedAt) < utcCutoff
            orderby o.CreatedAt
            select o;

        return await query.Take(batchSize).ToListAsync(cancellationToken);
    }

    public void Add(Order order) => _db.Orders.Add(order);

    public void Update(Order order) => _db.Orders.Update(order);
}
