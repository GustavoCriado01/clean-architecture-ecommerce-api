using Microsoft.EntityFrameworkCore;
using Store.Application.Common;
using Store.Application.Exports;
using Store.Domain.Inventory;
using Store.Domain.Operations;
using Store.Domain.Payments;
using Store.Domain.Shipping;
using Store.Infrastructure.Persistence;

namespace Store.Infrastructure.Exports;

/// <summary>
/// Consultas read-side da exportação (ADR-047). Projeções AsNoTracking, com Take(limite+1)
/// e subconsultas correlacionadas (sem N+1). VOs convertidos (Email/Sku) e Money são
/// materializados como tipos simples no anônimo e o mapeamento final/máscara LGPD ocorre
/// em memória.
/// </summary>
internal sealed class AdminExportQueries : IAdminExportQueries
{
    private readonly StoreDbContext _db;

    public AdminExportQueries(StoreDbContext db) => _db = db;

    /// <summary>Normaliza para UTC — colunas são `timestamptz` e o Npgsql exige Kind=Utc.</summary>
    private static DateTime? Utc(DateTime? value) => value is null
        ? null
        : (value.Value.Kind == DateTimeKind.Utc ? value.Value : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc));

    public async Task<IReadOnlyList<OrderExportRow>> QueryOrdersAsync(
        OrderExportFilters f, int take, CancellationToken ct)
    {
        var q = _db.Orders.AsNoTracking().AsQueryable();

        var from = Utc(f.DateFrom);
        var to = Utc(f.DateTo);
        if (from is not null) q = q.Where(o => o.CreatedAt >= from);
        if (to is not null) q = q.Where(o => o.CreatedAt <= to);
        if (f.Status is not null) q = q.Where(o => o.Status == f.Status);
        if (f.CustomerId is not null) q = q.Where(o => o.CustomerId == f.CustomerId);
        if (!string.IsNullOrWhiteSpace(f.OrderNumber))
            q = q.Where(o => o.OrderNumber.Contains(f.OrderNumber!));

        // 1) Projeção-base do pedido (colunas próprias/owned). Sem subconsultas mistas →
        //    tradução simples e confiável.
        var baseRows = await q
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.CreatedAt,
                o.Status,
                o.CustomerId,
                CustName = o.CustomerSnapshot.Name,
                CustEmail = o.CustomerSnapshot.Email,
                Subtotal = o.Subtotal.Amount,
                Discount = o.Discount.Amount,
                Shipping = o.ShippingCost.Amount,
                Total = o.Total.Amount,
                o.CouponCode,
                ItemCount = o.Items.Count,
                City = o.ShippingAddress.City,
                State = o.ShippingAddress.State,
                o.TrackingCode,
            })
            .Take(take)
            .ToListAsync(ct);

        if (baseRows.Count == 0) return Array.Empty<OrderExportRow>();

        // 2) Lookups em lote por id (evita N+1 e projeção mista pesada).
        var orderIds = baseRows.Select(r => r.Id).ToList();
        var customerIds = baseRows.Select(r => r.CustomerId).Distinct().ToList();

        var payments = await _db.Payments.AsNoTracking()
            .Where(p => orderIds.Contains(p.OrderId))
            .Select(p => new { p.OrderId, p.Status, p.Method, p.Provider, p.ExternalPaymentId, p.CreatedAt })
            .ToListAsync(ct);
        var latestPayment = payments
            .GroupBy(p => p.OrderId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.CreatedAt).First());

        var shipments = await _db.Shipments.AsNoTracking()
            .Where(s => orderIds.Contains(s.OrderId))
            .Select(s => new { s.OrderId, s.Status })
            .ToListAsync(ct);
        var shipmentByOrder = shipments
            .GroupBy(s => s.OrderId)
            .ToDictionary(g => g.Key, g => g.First().Status);

        var issueOrderIds = (await _db.OrderOperationalIssues.AsNoTracking()
            .Where(i => orderIds.Contains(i.OrderId)
                && (i.Status == OperationalIssueStatus.Open || i.Status == OperationalIssueStatus.InProgress))
            .Select(i => i.OrderId).Distinct().ToListAsync(ct)).ToHashSet();

        var anonymizedCustomers = (await _db.Customers.AsNoTracking()
            .Where(c => customerIds.Contains(c.Id) && c.IsAnonymized)
            .Select(c => c.Id).ToListAsync(ct)).ToHashSet();

        return baseRows.Select(o =>
        {
            var anon = anonymizedCustomers.Contains(o.CustomerId);
            latestPayment.TryGetValue(o.Id, out var pay);
            shipmentByOrder.TryGetValue(o.Id, out var shipStatus);
            return new OrderExportRow(
                o.OrderNumber,
                o.CreatedAt,
                o.Status.ToString(),
                pay?.Status.ToString(),
                shipmentByOrder.ContainsKey(o.Id) ? shipStatus.ToString() : null,
                // LGPD (ADR-045): cliente atualmente anonimizado → mascara identificação no pedido.
                anon ? "Cliente Anonimizado" : o.CustName,
                anon ? string.Empty : o.CustEmail,
                anon,
                o.Subtotal,
                o.Discount,
                o.Shipping,
                o.Total,
                pay?.Method,
                pay?.Provider,
                pay?.ExternalPaymentId,
                o.CouponCode,
                o.ItemCount,
                o.City,
                o.State,
                o.TrackingCode,
                issueOrderIds.Contains(o.Id));
        }).ToList();
    }

    public async Task<IReadOnlyList<CustomerExportRow>> QueryCustomersAsync(
        CustomerExportFilters f, int take, CancellationToken ct)
    {
        var q = (f.Scope switch
        {
            SoftDeleteScope.NotDeleted => _db.Customers.Where(c => !c.IsDeleted),
            SoftDeleteScope.OnlyDeleted => _db.Customers.Where(c => c.IsDeleted),
            _ => _db.Customers.AsQueryable(),
        }).AsNoTracking();

        var from = Utc(f.DateFrom);
        var to = Utc(f.DateTo);
        if (f.Anonymized is not null) q = q.Where(c => c.IsAnonymized == f.Anonymized);
        if (f.Marketing is not null) q = q.Where(c => c.AcceptsMarketingEmails == f.Marketing);
        if (from is not null) q = q.Where(c => c.CreatedAt >= from);
        if (to is not null) q = q.Where(c => c.CreatedAt <= to);
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var term = f.Search!.Trim();
            q = q.Where(c => c.Name.Contains(term) || c.Email.Value.Contains(term));
        }

        var raw = await q
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new
            {
                c.Id,
                c.Name,
                Email = c.Email.Value,
                c.Phone,
                c.Document,
                c.IsDeleted,
                c.IsAnonymized,
                c.AcceptsMarketingEmails,
                c.MarketingConsentAcceptedAt,
                c.TermsAcceptedAt,
                c.PrivacyPolicyAcceptedAt,
                c.CreatedAt,
                OrdersCount = _db.Orders.Count(o => o.CustomerId == c.Id),
            })
            .Take(take)
            .ToListAsync(ct);

        return raw.Select(c => new CustomerExportRow(
            c.Id,
            c.Name,
            c.Email,
            // Anonimizado → sem telefone/documento; documento só quando permitido (Administrator).
            c.IsAnonymized ? null : c.Phone,
            c.IsAnonymized || !f.IncludeDocument ? null : c.Document,
            c.IsDeleted,
            c.IsAnonymized,
            c.AcceptsMarketingEmails,
            c.MarketingConsentAcceptedAt,
            c.TermsAcceptedAt,
            c.PrivacyPolicyAcceptedAt,
            c.CreatedAt,
            c.OrdersCount)).ToList();
    }

    public async Task<IReadOnlyList<ProductExportRow>> QueryProductsAsync(
        ProductExportFilters f, int take, CancellationToken ct)
    {
        var q = (f.Scope switch
        {
            SoftDeleteScope.NotDeleted => _db.Products.Where(p => !p.IsDeleted),
            SoftDeleteScope.OnlyDeleted => _db.Products.Where(p => p.IsDeleted),
            _ => _db.Products.AsQueryable(),
        }).AsNoTracking();

        if (f.CategoryId is not null) q = q.Where(p => p.CategoryId == f.CategoryId);
        if (f.IsActive is not null) q = q.Where(p => p.IsActive == f.IsActive);
        if (!string.IsNullOrWhiteSpace(f.Term))
        {
            var term = f.Term!.Trim();
            q = q.Where(p => p.Name.Contains(term) || p.Sku.Value.Contains(term));
        }

        var raw = await q
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                p.Name,
                Sku = p.Sku.Value,
                p.CategoryId,
                p.IsActive,
                p.IsDeleted,
                Price = p.Price.Amount,
                Promo = p.PromotionalPrice != null ? (decimal?)p.PromotionalPrice.Amount : null,
                p.Stock,
                Category = _db.Categories.Where(cat => cat.Id == p.CategoryId)
                    .Select(cat => cat.Name).FirstOrDefault(),
                Reserved = _db.InventoryReservations
                    .Where(res => res.ProductId == p.Id && res.Status == ReservationStatus.Active)
                    .Sum(res => (int?)res.Quantity) ?? 0,
            })
            .Take(take)
            .ToListAsync(ct);

        var rows = raw.Select(p => new ProductExportRow(
            p.Id, p.Name, p.Sku, p.Category, p.IsActive, p.IsDeleted, p.Price, p.Promo,
            p.Stock, p.Reserved, p.Stock - p.Reserved)).ToList();

        // Filtro de estoque baixo aplicado em memória (sobre o disponível) — ADR-047.
        if (f.LowStockOnly == true)
        {
            var threshold = f.LowStockThreshold ?? 5;
            rows = rows.Where(r => r.AvailableStock <= threshold).ToList();
        }

        return rows;
    }
}
