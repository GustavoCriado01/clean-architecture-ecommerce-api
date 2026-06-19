using Store.Domain.Inventory;

namespace Store.Application.Common;

/// <summary>Filtros de busca do livro-razão de estoque. Todos opcionais.</summary>
public sealed record MovementFilters(
    Guid? ProductId = null,
    string? Sku = null,
    string? Search = null,
    MovementType? MovementType = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? OrderNumber = null,
    Guid? PerformedByUserId = null);
