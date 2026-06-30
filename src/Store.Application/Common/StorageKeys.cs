namespace Store.Application.Common;

/// <summary>
/// Gera storage keys padronizadas, independentes do provider. Centralizar aqui
/// garante consistência (e testabilidade) do layout de pastas no bucket.
/// </summary>
public static class StorageKeys
{
    public const string ImageExtension = ".webp";

    /// <summary>product-images/{productId}/{imageId}.webp</summary>
    public static string ProductImage(Guid productId, Guid imageId) =>
        $"product-images/{productId}/{imageId}{ImageExtension}";

    /// <summary>product-images/{productId}/{imageId}-thumb.webp</summary>
    public static string ProductImageThumbnail(Guid productId, Guid imageId) =>
        $"product-images/{productId}/{imageId}-thumb{ImageExtension}";

    /// <summary>store-assets/{name}.webp (ex.: logo, home-hero)</summary>
    public static string StoreAsset(string name) =>
        $"store-assets/{name}{ImageExtension}";

    /// <summary>email-assets/{templateKey}.webp</summary>
    public static string EmailAsset(string templateKey) =>
        $"email-assets/{templateKey}{ImageExtension}";

    /// <summary>promotions/{bannerId}.webp</summary>
    public static string PromotionBanner(Guid bannerId) =>
        $"promotions/{bannerId}{ImageExtension}";

    /// <summary>order-invoices/{orderId}/{fileId}.pdf</summary>
    public static string OrderInvoicePdf(Guid orderId, Guid fileId) =>
        $"order-invoices/{orderId}/{fileId}.pdf";

    /// <summary>order-invoices/{orderId}/{fileId}.xml</summary>
    public static string OrderInvoiceXml(Guid orderId, Guid fileId) =>
        $"order-invoices/{orderId}/{fileId}.xml";
}
