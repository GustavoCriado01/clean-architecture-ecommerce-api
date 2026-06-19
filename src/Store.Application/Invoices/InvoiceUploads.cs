using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Invoices;

namespace Store.Application.Invoices;

/// <summary>
/// Tipos de conteúdo aceitos para os arquivos da nota fiscal e helpers de upload
/// ao object storage (Cloudflare R2 via <see cref="IFileStorageProvider"/>).
/// </summary>
internal static class InvoiceUploads
{
    public static readonly string[] PdfContentTypes = { "application/pdf" };
    public static readonly string[] XmlContentTypes = { "application/xml", "text/xml" };

    public static async Task UploadPdfAsync(
        OrderInvoice invoice,
        Stream content,
        string contentType,
        IFileStorageProvider storage,
        DateTime now,
        CancellationToken ct)
    {
        var key = StorageKeys.OrderInvoicePdf(invoice.OrderId, Guid.NewGuid());
        var result = await storage.UploadAsync(
            new FileStorageUpload(content, key, Normalize(contentType, "application/pdf")), ct);
        invoice.SetFile(result.PublicUrl, result.StorageKey, now);
    }

    public static async Task UploadXmlAsync(
        OrderInvoice invoice,
        Stream content,
        string contentType,
        IFileStorageProvider storage,
        DateTime now,
        CancellationToken ct)
    {
        var key = StorageKeys.OrderInvoiceXml(invoice.OrderId, Guid.NewGuid());
        var result = await storage.UploadAsync(
            new FileStorageUpload(content, key, Normalize(contentType, "application/xml")), ct);
        invoice.SetXml(result.PublicUrl, result.StorageKey, now);
    }

    private static string Normalize(string? contentType, string fallback) =>
        string.IsNullOrWhiteSpace(contentType) ? fallback : contentType;
}
