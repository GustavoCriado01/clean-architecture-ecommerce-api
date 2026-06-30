using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Reviews;

/// <summary>
/// Avaliação de um produto por um cliente (1..5 estrelas + comentário). Um cliente
/// avalia cada produto no máximo uma vez (índice único). O admin pode responder e
/// reagir ("amei"/"resolvido"); clientes reagem "amei" via
/// <see cref="ProductReviewReaction"/>. O nome do cliente é fotografado no momento
/// da avaliação (consistência mesmo após troca/anonimização).
/// </summary>
public sealed class ProductReview : Entity
{
    public Guid ProductId { get; private set; }
    public Guid CustomerId { get; private set; }
    public string CustomerName { get; private set; } = null!;
    public int Rating { get; private set; }
    public string Comment { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public string? AdminReply { get; private set; }
    public DateTime? AdminReplyAt { get; private set; }
    public bool AdminLoved { get; private set; }
    public bool AdminResolved { get; private set; }

    private ProductReview() { }

    public ProductReview(Guid productId, Guid customerId, string customerName, int rating, string comment, DateTime now)
    {
        if (productId == Guid.Empty) throw new DomainException("Produto é obrigatório.");
        if (customerId == Guid.Empty) throw new DomainException("Cliente é obrigatório.");
        ProductId = productId;
        CustomerId = customerId;
        CustomerName = Clean(customerName) ?? "Cliente";
        CreatedAt = now;
        Apply(rating, comment, now);
    }

    /// <summary>Edição da própria avaliação pelo cliente.</summary>
    public void EditByCustomer(int rating, string comment, DateTime now) => Apply(rating, comment, now);

    private void Apply(int rating, string comment, DateTime now)
    {
        if (rating is < 1 or > 5) throw new DomainException("A nota deve ser de 1 a 5.");
        var text = Clean(comment) ?? throw new DomainException("O comentário é obrigatório.");
        if (text.Length > 1000) throw new DomainException("Comentário excede 1000 caracteres.");
        Rating = rating;
        Comment = text;
        UpdatedAt = now;
    }

    public void SetAdminReply(string? reply, DateTime now)
    {
        var text = Clean(reply);
        if (text is not null && text.Length > 1000) throw new DomainException("Resposta excede 1000 caracteres.");
        AdminReply = text;
        AdminReplyAt = text is null ? null : now;
        UpdatedAt = now;
    }

    public void SetAdminLoved(bool loved, DateTime now)
    {
        AdminLoved = loved;
        UpdatedAt = now;
    }

    public void SetAdminResolved(bool resolved, DateTime now)
    {
        AdminResolved = resolved;
        UpdatedAt = now;
    }

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
