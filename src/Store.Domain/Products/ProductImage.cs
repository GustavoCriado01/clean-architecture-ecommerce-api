using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Products;

/// <summary>
/// Imagem de um produto. A entidade é controlada pelo agregado <see cref="Product"/>:
/// criação, ordenação e troca de imagem principal só acontecem via métodos do produto.
/// </summary>
public sealed class ProductImage : Entity
{
    public Guid ProductId { get; private set; }
    public string StorageKey { get; private set; } = null!;
    public string Url { get; private set; } = null!;
    public string? ThumbnailUrl { get; private set; }
    public string AltText { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }
    public bool IsMain { get; private set; }
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ProductImage() { }

    internal ProductImage(
        Guid id,
        Guid productId,
        string storageKey,
        string url,
        string? thumbnailUrl,
        string altText,
        int sortOrder,
        bool isMain,
        string contentType,
        long sizeBytes,
        DateTime createdAt)
    {
        if (string.IsNullOrWhiteSpace(storageKey)) throw new DomainException("StorageKey é obrigatória.");
        if (string.IsNullOrWhiteSpace(url)) throw new DomainException("Url da imagem é obrigatória.");
        if (string.IsNullOrWhiteSpace(contentType)) throw new DomainException("ContentType é obrigatório.");
        if (sizeBytes < 0) throw new DomainException("Tamanho da imagem não pode ser negativo.");

        Id = id;
        ProductId = productId;
        StorageKey = storageKey;
        Url = url;
        ThumbnailUrl = thumbnailUrl;
        AltText = altText?.Trim() ?? string.Empty;
        SortOrder = sortOrder;
        IsMain = isMain;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        CreatedAt = createdAt;
    }

    internal void MarkAsMain(bool value) => IsMain = value;

    internal void ChangeSortOrder(int sortOrder) => SortOrder = sortOrder;
}
