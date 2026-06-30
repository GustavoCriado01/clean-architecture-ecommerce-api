using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Reviews;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class ReviewRepository : IReviewRepository
{
    private readonly StoreDbContext _db;

    public ReviewRepository(StoreDbContext db) => _db = db;

    public Task<ProductReview?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.ProductReviews.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<ProductReview?> GetByProductAndCustomerAsync(Guid productId, Guid customerId, CancellationToken cancellationToken) =>
        _db.ProductReviews.FirstOrDefaultAsync(r => r.ProductId == productId && r.CustomerId == customerId, cancellationToken);

    public async Task<PagedResult<ProductReview>> ListByProductAsync(Guid productId, PaginationRequest pagination, CancellationToken cancellationToken)
    {
        var query = _db.ProductReviews.AsNoTracking().Where(r => r.ProductId == productId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<ProductReview>(items, pagination.Page, pagination.PageSize, total);
    }

    public async Task<PagedResult<ProductReview>> ListRecentAsync(PaginationRequest pagination, CancellationToken cancellationToken)
    {
        var query = _db.ProductReviews.AsNoTracking();
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<ProductReview>(items, pagination.Page, pagination.PageSize, total);
    }

    public async Task<ReviewAggregate> GetAggregateAsync(Guid productId, CancellationToken cancellationToken)
    {
        var rows = _db.ProductReviews.AsNoTracking().Where(r => r.ProductId == productId);
        var count = await rows.CountAsync(cancellationToken);
        if (count == 0) return new ReviewAggregate(0, 0);
        var avg = await rows.AverageAsync(r => (double)r.Rating, cancellationToken);
        return new ReviewAggregate(avg, count);
    }

    public async Task<IReadOnlyDictionary<Guid, ReviewAggregate>> GetAggregatesAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0) return new Dictionary<Guid, ReviewAggregate>();
        var grouped = await _db.ProductReviews.AsNoTracking()
            .Where(r => productIds.Contains(r.ProductId))
            .GroupBy(r => r.ProductId)
            .Select(g => new { ProductId = g.Key, Average = g.Average(r => (double)r.Rating), Count = g.Count() })
            .ToListAsync(cancellationToken);
        return grouped.ToDictionary(g => g.ProductId, g => new ReviewAggregate(g.Average, g.Count));
    }

    public async Task<IReadOnlyList<TopRatedProduct>> GetTopRatedAsync(int limit, int minCount, CancellationToken cancellationToken)
    {
        return await _db.ProductReviews.AsNoTracking()
            .GroupBy(r => r.ProductId)
            .Select(g => new { ProductId = g.Key, Average = g.Average(r => (double)r.Rating), Count = g.Count() })
            .Where(g => g.Count >= minCount)
            .OrderByDescending(g => g.Average).ThenByDescending(g => g.Count)
            .Take(limit)
            .Select(g => new TopRatedProduct(g.ProductId, g.Average, g.Count))
            .ToListAsync(cancellationToken);
    }

    public void Add(ProductReview review) => _db.ProductReviews.Add(review);
    public void Remove(ProductReview review) => _db.ProductReviews.Remove(review);

    public Task<ProductReviewReaction?> GetReactionAsync(Guid reviewId, Guid customerId, CancellationToken cancellationToken) =>
        _db.ProductReviewReactions.FirstOrDefaultAsync(x => x.ReviewId == reviewId && x.CustomerId == customerId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountReactionsAsync(IReadOnlyCollection<Guid> reviewIds, CancellationToken cancellationToken)
    {
        if (reviewIds.Count == 0) return new Dictionary<Guid, int>();
        var grouped = await _db.ProductReviewReactions.AsNoTracking()
            .Where(x => reviewIds.Contains(x.ReviewId))
            .GroupBy(x => x.ReviewId)
            .Select(g => new { ReviewId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        return grouped.ToDictionary(g => g.ReviewId, g => g.Count);
    }

    public async Task<IReadOnlySet<Guid>> LovedReviewIdsAsync(IReadOnlyCollection<Guid> reviewIds, Guid customerId, CancellationToken cancellationToken)
    {
        if (reviewIds.Count == 0) return new HashSet<Guid>();
        var ids = await _db.ProductReviewReactions.AsNoTracking()
            .Where(x => x.CustomerId == customerId && reviewIds.Contains(x.ReviewId))
            .Select(x => x.ReviewId)
            .ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }

    public void AddReaction(ProductReviewReaction reaction) => _db.ProductReviewReactions.Add(reaction);
    public void RemoveReaction(ProductReviewReaction reaction) => _db.ProductReviewReactions.Remove(reaction);
}
