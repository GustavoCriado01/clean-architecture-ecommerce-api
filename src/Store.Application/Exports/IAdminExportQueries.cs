namespace Store.Application.Exports;

/// <summary>
/// Consultas read-side da exportação (ADR-047). Projeções diretas para *ExportRow,
/// AsNoTracking, com <paramref name="take"/> = limite+1 para detectar excesso sem
/// materializar tudo. Sem N+1; respeitam LGPD (anonimização) na própria projeção.
/// </summary>
public interface IAdminExportQueries
{
    Task<IReadOnlyList<OrderExportRow>> QueryOrdersAsync(
        OrderExportFilters filters, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerExportRow>> QueryCustomersAsync(
        CustomerExportFilters filters, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductExportRow>> QueryProductsAsync(
        ProductExportFilters filters, int take, CancellationToken cancellationToken);
}
