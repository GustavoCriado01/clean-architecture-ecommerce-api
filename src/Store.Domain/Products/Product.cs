using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Products;

public sealed class Product : AggregateRoot, ISoftDeletable
{
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = string.Empty;
    public Sku Sku { get; private set; } = null!;
    public Money Price { get; private set; } = null!;
    public Money? PromotionalPrice { get; private set; }
    public int Stock { get; private set; }
    public bool IsActive { get; private set; }
    public Guid CategoryId { get; private set; }

    // Delete lógico (ADR-038): distinto de IsActive. Produto deletado some da
    // Store, não entra no carrinho e não pode ser comprado, mas permanece no
    // banco para pedidos antigos (snapshot), estoque e auditoria.
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedByAdminUserId { get; private set; }
    public string? DeleteReason { get; private set; }

    private readonly List<ProductImage> _images = new();
    public IReadOnlyCollection<ProductImage> Images => _images.AsReadOnly();

    public Money EffectivePrice => PromotionalPrice ?? Price;

    /// <summary>Imagem principal (a marcada como main, ou a de menor ordem).</summary>
    public ProductImage? MainImage =>
        _images.FirstOrDefault(i => i.IsMain) ?? _images.OrderBy(i => i.SortOrder).FirstOrDefault();

    private Product() { }

    public Product(string name, string description, Sku sku, Money price, int stock, Guid categoryId)
    {
        if (sku is null) throw new DomainException("SKU é obrigatório.");
        if (price is null) throw new DomainException("Preço é obrigatório.");
        // v1 (ADR-044): preço deve ser maior que zero. Produto gratuito é evolução
        // futura com regra explícita (flag de produto gratuito) — não permitido agora.
        if (price.IsNegative || price.IsZero) throw new DomainException("Preço deve ser maior que zero.");
        if (stock < 0) throw new DomainException("Estoque não pode ser negativo.");
        if (categoryId == Guid.Empty) throw new DomainException("Categoria é obrigatória.");

        SetName(name);
        SetDescription(description);
        Sku = sku;
        Price = price;
        Stock = stock;
        CategoryId = categoryId;
        IsActive = true;

        Raise(new ProductCreatedDomainEvent(Id));
    }

    public void Rename(string name) => SetName(name);

    public void UpdateDescription(string description) => SetDescription(description);

    // BUGFIX SPRINT — SKU passa a ser editável no admin. A regra de unicidade
    // continua na Application (ExistsBySkuAsync + checagem contra o próprio
    // produto). Aqui o domínio só valida o formato do VO.
    public void ChangeSku(Sku newSku)
    {
        if (newSku is null) throw new DomainException("SKU é obrigatório.");
        Sku = newSku;
    }

    public void ChangePrice(Money newPrice)
    {
        if (newPrice is null) throw new DomainException("Preço é obrigatório.");
        // v1 (ADR-044): preço zero bloqueado (ver construtor).
        if (newPrice.IsNegative || newPrice.IsZero) throw new DomainException("Preço deve ser maior que zero.");

        Price = newPrice;

        if (PromotionalPrice is not null && PromotionalPrice > newPrice)
            PromotionalPrice = null;
    }

    public void ApplyPromotionalPrice(Money promotionalPrice)
    {
        if (promotionalPrice is null) throw new DomainException("Preço promocional é obrigatório.");
        // v1 (ADR-044): preço promocional, quando informado, deve ser maior que zero.
        if (promotionalPrice.IsNegative || promotionalPrice.IsZero) throw new DomainException("Preço promocional deve ser maior que zero.");
        if (promotionalPrice > Price) throw new DomainException("Preço promocional não pode ser maior que o preço.");

        PromotionalPrice = promotionalPrice;
    }

    public void RemovePromotionalPrice() => PromotionalPrice = null;

    public void IncreaseStock(int quantity)
    {
        if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");

        var oldStock = Stock;
        Stock += quantity;
        Raise(new ProductStockChangedDomainEvent(Id, oldStock, Stock));
    }

    public void DecreaseStock(int quantity)
    {
        if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");
        if (quantity > Stock)
            throw new InsufficientStockException(
                $"Estoque insuficiente para o produto '{Name}' (disponível: {Stock}, solicitado: {quantity}).");

        var oldStock = Stock;
        Stock -= quantity;
        Raise(new ProductStockChangedDomainEvent(Id, oldStock, Stock));
    }

    public void Activate()
    {
        if (IsDeleted) throw new DomainException("Produto removido não pode ser ativado. Restaure-o primeiro.");
        IsActive = true;
    }

    public void Deactivate() => IsActive = false;

    /// <summary>Delete lógico (ADR-038). Idempotente por design: lança se já removido.</summary>
    public void SoftDelete(Guid adminUserId, string? reason, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório para remover.");
        if (IsDeleted) throw new DomainException("Produto já está removido.");

        IsDeleted = true;
        DeletedAt = now;
        DeletedByAdminUserId = adminUserId;
        DeleteReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>
    /// Restaura um produto removido logicamente. A verificação de conflito de
    /// unicidade (SKU) é responsabilidade da camada de aplicação antes de chamar.
    /// </summary>
    public void Restore(Guid adminUserId, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório para restaurar.");
        if (!IsDeleted) throw new DomainException("Produto não está removido.");

        IsDeleted = false;
        DeletedAt = null;
        DeletedByAdminUserId = null;
        DeleteReason = null;
    }

    public void AssignToCategory(Guid categoryId)
    {
        if (categoryId == Guid.Empty) throw new DomainException("Categoria é obrigatória.");
        CategoryId = categoryId;
    }

    // ---- Imagens -----------------------------------------------------------

    /// <summary>
    /// Adiciona uma imagem. A primeira imagem do produto vira automaticamente a
    /// principal. A ordem (SortOrder) segue a quantidade atual de imagens.
    /// </summary>
    public ProductImage AddImage(
        Guid imageId,
        string storageKey,
        string url,
        string? thumbnailUrl,
        string altText,
        string contentType,
        long sizeBytes,
        DateTime createdAt)
    {
        if (imageId == Guid.Empty) throw new DomainException("Id da imagem é obrigatório.");

        var isFirst = _images.Count == 0;
        var image = new ProductImage(
            id: imageId,
            productId: Id,
            storageKey: storageKey,
            url: url,
            thumbnailUrl: thumbnailUrl,
            altText: altText,
            sortOrder: _images.Count,
            isMain: isFirst,
            contentType: contentType,
            sizeBytes: sizeBytes,
            createdAt: createdAt);

        _images.Add(image);
        return image;
    }

    /// <summary>Define qual imagem é a principal, desmarcando as demais.</summary>
    public void SetMainImage(Guid imageId)
    {
        var target = _images.FirstOrDefault(i => i.Id == imageId)
            ?? throw new DomainException("Imagem não encontrada para este produto.");

        foreach (var image in _images)
            image.MarkAsMain(image.Id == target.Id);
    }

    /// <summary>
    /// Remove uma imagem. Se a removida era a principal, promove a imagem de
    /// menor ordem restante. Retorna a imagem removida para que a camada de
    /// aplicação apague os objetos do storage.
    /// </summary>
    public ProductImage RemoveImage(Guid imageId)
    {
        var target = _images.FirstOrDefault(i => i.Id == imageId)
            ?? throw new DomainException("Imagem não encontrada para este produto.");

        _images.Remove(target);

        // Reordena para manter SortOrder contíguo.
        var ordered = _images.OrderBy(i => i.SortOrder).ToList();
        for (var i = 0; i < ordered.Count; i++)
            ordered[i].ChangeSortOrder(i);

        if (target.IsMain && ordered.Count > 0)
            ordered[0].MarkAsMain(true);

        return target;
    }

    public void EnsureCanBeSold(int quantity)
    {
        if (IsDeleted)
            throw new DomainException($"Produto '{Name}' não está mais disponível.");
        if (!IsActive)
            throw new DomainException($"Produto '{Name}' está inativo e não pode ser vendido.");
        if (quantity <= 0)
            throw new DomainException("Quantidade deve ser maior que zero.");
        if (Stock < quantity)
            throw new InsufficientStockException(
                $"Estoque insuficiente para o produto '{Name}' (disponível: {Stock}, solicitado: {quantity}).");
    }

    private void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Nome é obrigatório.");
        var trimmed = name.Trim();
        if (trimmed.Length is < 3 or > 200)
            throw new DomainException("Nome deve ter entre 3 e 200 caracteres.");
        Name = trimmed;
    }

    private void SetDescription(string description)
    {
        var value = description?.Trim() ?? string.Empty;
        if (value.Length > 2000)
            throw new DomainException("Descrição excede 2000 caracteres.");
        Description = value;
    }
}
