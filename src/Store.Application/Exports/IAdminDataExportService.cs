namespace Store.Application.Exports;

/// <summary>
/// Orquestra a exportação síncrona (ADR-047): valida limites/período, consulta via
/// projeção, escreve CSV/XLSX, registra <c>AdminAuditLog</c> e devolve o arquivo. NÃO
/// expõe dados sensíveis; respeita LGPD/anonimização (na projeção) e o documento só sai
/// para Administrator (decidido pelo caller via filtros).
/// </summary>
public interface IAdminDataExportService
{
    Task<ExportResult> ExportOrdersAsync(OrderExportFilters filters, ExportFormat format, CancellationToken cancellationToken);
    Task<ExportResult> ExportCustomersAsync(CustomerExportFilters filters, ExportFormat format, CancellationToken cancellationToken);
    Task<ExportResult> ExportProductsAsync(ProductExportFilters filters, ExportFormat format, CancellationToken cancellationToken);
}
