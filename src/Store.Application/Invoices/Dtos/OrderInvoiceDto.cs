namespace Store.Application.Invoices.Dtos;

/// <summary>Detalhe da nota fiscal (admin e cliente). Não expõe storage keys.</summary>
public sealed record OrderInvoiceDto(
    Guid Id,
    Guid OrderId,
    string InvoiceNumber,
    string InvoiceKey,
    string? InvoiceFileUrl,
    string? InvoiceXmlUrl,
    bool IsCancelled,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? CancelledAt,
    Guid? UploadedByUserId);

/// <summary>Item de listagem (admin) com dados do pedido e do cliente.</summary>
public sealed record OrderInvoiceSummaryDto(
    Guid Id,
    Guid OrderId,
    string OrderNumber,
    Guid CustomerId,
    string CustomerName,
    string InvoiceNumber,
    string InvoiceKey,
    bool IsCancelled,
    DateTime CreatedAt);
