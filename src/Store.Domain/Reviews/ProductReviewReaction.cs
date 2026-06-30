using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Reviews;

/// <summary>
/// Reação "amei" de um cliente a uma avaliação. Um cliente reage no máximo uma vez
/// por avaliação (índice único ReviewId+CustomerId). A contagem de "amei" é
/// derivada por consulta (sem denormalização).
/// </summary>
public sealed class ProductReviewReaction : Entity
{
    public Guid ReviewId { get; private set; }
    public Guid CustomerId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ProductReviewReaction() { }

    public ProductReviewReaction(Guid reviewId, Guid customerId, DateTime now)
    {
        if (reviewId == Guid.Empty) throw new DomainException("Avaliação é obrigatória.");
        if (customerId == Guid.Empty) throw new DomainException("Cliente é obrigatório.");
        ReviewId = reviewId;
        CustomerId = customerId;
        CreatedAt = now;
    }
}
