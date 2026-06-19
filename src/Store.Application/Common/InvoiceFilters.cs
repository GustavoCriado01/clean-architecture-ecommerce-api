namespace Store.Application.Common;

/// <summary>Filtros de busca de notas fiscais (admin). Todos opcionais.</summary>
public sealed record InvoiceFilters(
    string? InvoiceNumber = null,
    string? InvoiceKey = null,
    string? OrderNumber = null,
    string? CustomerTerm = null,
    bool? IsCancelled = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null);
