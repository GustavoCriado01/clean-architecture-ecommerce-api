using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Exceptions;
using Store.Domain.Orders;
using EmailVo = Store.Domain.ValueObjects.Email;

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

    public async Task<IReadOnlyList<OrderLookupItem>> SearchForLookupAsync(
        string? term, int limit, CancellationToken cancellationToken)
    {
        if (limit <= 0) limit = 10;

        var query =
            from o in _db.Orders.AsNoTracking()
            join c in _db.Customers.AsNoTracking() on o.CustomerId equals c.Id
            select new { o.Id, o.OrderNumber, o.Status, o.CreatedAt, CustomerName = c.Name, CustomerEmail = c.Email };

        if (!string.IsNullOrWhiteSpace(term))
        {
            var trimmed = term.Trim();
            var pattern = $"%{trimmed}%";
            // E-mail é value object convertido: ILike sobre ele não traduz, mas a
            // IGUALDADE sim (o conversor é aplicado à constante). Por isso e-mail
            // casa por igualdade (termo completo), número e nome por "contains".
            var email = TryParseEmail(trimmed);
            query = email is not null
                ? query.Where(x => EF.Functions.ILike(x.OrderNumber, pattern)
                                || EF.Functions.ILike(x.CustomerName, pattern)
                                || x.CustomerEmail == email)
                : query.Where(x => EF.Functions.ILike(x.OrderNumber, pattern)
                                || EF.Functions.ILike(x.CustomerName, pattern));
        }

        // Materializa o Email como VO (o conversor lê a coluna) e converte em
        // memória — projetar c.Email.Value direto no SQL não é traduzível.
        var rows = await query
            .OrderByDescending(x => x.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new OrderLookupItem(
                r.Id, r.OrderNumber, r.CustomerName, r.CustomerEmail.Value, r.Status, r.CreatedAt))
            .ToList();
    }

    private static EmailVo? TryParseEmail(string value)
    {
        try { return new EmailVo(value); }
        catch (DomainException) { return null; }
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
        // ao cutoff. Sem histórico, cai no CreatedAt do próprio pedido.
        var lastChange =
            from h in _db.OrderStatusHistory
            group h by h.OrderId into g
            select new { OrderId = g.Key, LastAt = g.Max(x => x.CreatedAt) };

        var query =
            from o in _db.Orders
            where intermediate.Contains(o.Status)
            join lc in lastChange on o.Id equals lc.OrderId into lcj
            from lc in lcj.DefaultIfEmpty()
            let effectiveAt = lc != null ? lc.LastAt : o.CreatedAt
            where effectiveAt < utcCutoff
            orderby o.CreatedAt
            select o;

        return await query.Take(batchSize).ToListAsync(cancellationToken);
    }

    public void Add(Order order) => _db.Orders.Add(order);

    public void Update(Order order) => _db.Orders.Update(order);
}
