using Store.Domain.Orders;

namespace Store.Application.Exports;

/// <summary>Linha de exportação de PEDIDO (uma linha por pedido — ADR-047). Projeção leve.</summary>
public sealed record OrderExportRow(
    string OrderNumber,
    DateTime CreatedAt,
    string OrderStatus,
    string? PaymentStatus,
    string? ShipmentStatus,
    string CustomerName,
    string CustomerEmail,
    bool CustomerAnonymized,
    decimal Subtotal,
    decimal Discount,
    decimal ShippingCost,
    decimal Total,
    string? PaymentMethod,
    string? PaymentProvider,
    string? ExternalPaymentId,
    string? CouponCode,
    int ItemCount,
    string? City,
    string? State,
    string? TrackingCode,
    bool HasOperationalIssue);

/// <summary>Linha de exportação de CLIENTE (ADR-045/047). Anonimizado é mascarado na projeção.</summary>
public sealed record CustomerExportRow(
    Guid Id,
    string Name,
    string Email,
    string? Phone,
    string? Document,
    bool IsDeleted,
    bool IsAnonymized,
    bool AcceptsMarketing,
    DateTime? MarketingConsentAcceptedAt,
    DateTime? TermsAcceptedAt,
    DateTime? PrivacyPolicyAcceptedAt,
    DateTime CreatedAt,
    int OrdersCount);

/// <summary>Linha de exportação de PRODUTO (ADR-047).</summary>
public sealed record ProductExportRow(
    Guid Id,
    string Name,
    string Sku,
    string? Category,
    bool IsActive,
    bool IsDeleted,
    decimal Price,
    decimal? PromotionalPrice,
    int Stock,
    int ReservedStock,
    int AvailableStock);

// ---- Filtros de exportação (espelham as listagens) -----------------------------

/// <summary>Filtros da exportação de pedidos. Período (From/To) é obrigatório (validado no serviço).</summary>
public sealed record OrderExportFilters(
    DateTime? DateFrom,
    DateTime? DateTo,
    OrderStatus? Status,
    Guid? CustomerId,
    string? OrderNumber);

public sealed record CustomerExportFilters(
    string? Search,
    Store.Application.Common.SoftDeleteScope Scope,
    bool? Anonymized,
    bool? Marketing,
    DateTime? DateFrom,
    DateTime? DateTo,
    /// <summary>Só o Administrator recebe documento (CPF/CNPJ) — ADR-045/047.</summary>
    bool IncludeDocument);

public sealed record ProductExportFilters(
    string? Term,
    Guid? CategoryId,
    bool? IsActive,
    Store.Application.Common.SoftDeleteScope Scope,
    bool? LowStockOnly,
    int? LowStockThreshold);
