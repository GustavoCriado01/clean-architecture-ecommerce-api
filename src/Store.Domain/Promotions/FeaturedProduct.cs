using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Promotions;

/// <summary>
/// Curadoria de um produto numa seção da home (Ofertas/Em destaque). Quando uma
/// seção não tem nenhuma curadoria, o storefront cai no comportamento automático
/// (ofertas reais / busca). O preço/desconto continua no cadastro do produto —
/// aqui só se define QUAIS produtos aparecem e em que ordem.
/// </summary>
public sealed class FeaturedProduct : Entity
{
    public FeaturedSection Section { get; private set; }
    public Guid ProductId { get; private set; }
    public int SortOrder { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private FeaturedProduct() { }

    public FeaturedProduct(FeaturedSection section, Guid productId, int sortOrder, DateTime now)
    {
        if (productId == Guid.Empty) throw new DomainException("Produto é obrigatório.");
        if (sortOrder < 0) throw new DomainException("Ordem não pode ser negativa.");
        Section = section;
        ProductId = productId;
        SortOrder = sortOrder;
        CreatedAt = now;
    }

    public void Reorder(int sortOrder)
    {
        if (sortOrder < 0) throw new DomainException("Ordem não pode ser negativa.");
        SortOrder = sortOrder;
    }
}
