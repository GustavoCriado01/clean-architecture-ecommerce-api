using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;

namespace Store.Infrastructure.Persistence.Repositories;

/// <summary>
/// Read-model dos carrinhos elegíveis para recuperação. A elegibilidade roda em
/// SQL: carrinho com itens, parado desde antes do <c>cutoff</c>, de cliente com
/// opt-in de marketing e ainda sem registro de recuperação. As thumbnails dos
/// produtos são resolvidas em uma segunda consulta em lote (evita N+1).
/// </summary>
internal sealed class AbandonedCartQueryService : IAbandonedCartQueryService
{
    private readonly StoreDbContext _db;

    public AbandonedCartQueryService(StoreDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<EligibleAbandonedCart>> GetEligibleAsync(
        DateTime cutoffUtc,
        int batchSize,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from c in _db.Carts.AsNoTracking()
            join cust in _db.Customers.AsNoTracking() on c.CustomerId equals cust.Id
            where c.UpdatedAt < cutoffUtc
                && c.Items.Any()
                && cust.AcceptsMarketingEmails
                // LGPD (ADR-045): cliente anonimizado/removido nunca recebe recuperação.
                && !cust.IsAnonymized
                && !cust.IsDeleted
                && !_db.AbandonedCartRecoveries.Any(r => r.CartId == c.Id)
            orderby c.UpdatedAt
            select new { Cart = c, CustomerName = cust.Name, cust.Email })
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return Array.Empty<EligibleAbandonedCart>();

        var productIds = rows
            .SelectMany(r => r.Cart.Items.Select(i => i.ProductId))
            .Distinct()
            .ToList();

        // Thumbnail (ou imagem) principal de cada produto: IsMain primeiro, depois
        // menor SortOrder — mesma regra de Product.MainImage.
        var images = await _db.Products.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new
            {
                p.Id,
                Url = p.Images
                    .OrderByDescending(im => im.IsMain)
                    .ThenBy(im => im.SortOrder)
                    .Select(im => im.ThumbnailUrl ?? im.Url)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var imageById = images
            .Where(x => x.Url is not null)
            .ToDictionary(x => x.Id, x => x.Url!);

        return rows.Select(r => new EligibleAbandonedCart(
            r.Cart.Id,
            r.Cart.CustomerId,
            r.CustomerName,
            r.Email.Value,
            r.Cart.Items.Select(i => new EligibleAbandonedCartItem(
                i.ProductId,
                i.ProductName,
                i.Quantity,
                i.UnitPrice.Amount,
                i.UnitPrice.Currency,
                imageById.TryGetValue(i.ProductId, out var url) ? url : null)).ToList()))
            .ToList();
    }
}
