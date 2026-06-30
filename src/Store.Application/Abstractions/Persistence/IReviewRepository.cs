using Store.Application.Common;
using Store.Domain.Reviews;

namespace Store.Application.Abstractions.Persistence;

/// <summary>Média e contagem de avaliações de um produto.</summary>
public sealed record ReviewAggregate(double Average, int Count);

/// <summary>Produto no ranking dos mais bem avaliados.</summary>
public sealed record TopRatedProduct(Guid ProductId, double Average, int Count);

public interface IReviewRepository
{
    Task<ProductReview?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ProductReview?> GetByProductAndCustomerAsync(Guid productId, Guid customerId, CancellationToken cancellationToken);
    Task<PagedResult<ProductReview>> ListByProductAsync(Guid productId, PaginationRequest pagination, CancellationToken cancellationToken);
    Task<PagedResult<ProductReview>> ListRecentAsync(PaginationRequest pagination, CancellationToken cancellationToken);

    Task<ReviewAggregate> GetAggregateAsync(Guid productId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, ReviewAggregate>> GetAggregatesAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<TopRatedProduct>> GetTopRatedAsync(int limit, int minCount, CancellationToken cancellationToken);

    void Add(ProductReview review);
    void Remove(ProductReview review);

    // Reações "amei" de cliente.
    Task<ProductReviewReaction?> GetReactionAsync(Guid reviewId, Guid customerId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, int>> CountReactionsAsync(IReadOnlyCollection<Guid> reviewIds, CancellationToken cancellationToken);
    Task<IReadOnlySet<Guid>> LovedReviewIdsAsync(IReadOnlyCollection<Guid> reviewIds, Guid customerId, CancellationToken cancellationToken);
    void AddReaction(ProductReviewReaction reaction);
    void RemoveReaction(ProductReviewReaction reaction);
}
