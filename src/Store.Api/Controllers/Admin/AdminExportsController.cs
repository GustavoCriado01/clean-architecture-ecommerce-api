using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Auditing;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Exports;
using Store.Domain.Admin;
using Store.Domain.Orders;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Exportação de dados do Admin (ADR-047): CSV/XLSX de pedidos, clientes e produtos.
/// Síncrono, com limites e auditoria. RBAC por **permissão dedicada** de export. Pedidos
/// exigem período. Documento (CPF/CNPJ) só sai para Administrator. Ver `docs/exports.md`.
/// </summary>
[ApiController]
[Route("api/admin/exports")]
public sealed class AdminExportsController : ControllerBase
{
    private readonly IAdminDataExportService _exports;
    private readonly IAdminAuditContext _adminContext;

    public AdminExportsController(IAdminDataExportService exports, IAdminAuditContext adminContext)
    {
        _exports = exports;
        _adminContext = adminContext;
    }

    [HttpGet("orders")]
    [RequirePermission(Permission.ExportOrders)]
    public async Task<IActionResult> ExportOrders(
        [FromQuery] string format,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] OrderStatus? status,
        [FromQuery] Guid? customerId,
        [FromQuery] string? orderNumber,
        CancellationToken cancellationToken)
    {
        var fmt = ParseFormat(format);
        var filters = new OrderExportFilters(dateFrom, dateTo, status, customerId, orderNumber);
        var result = await _exports.ExportOrdersAsync(filters, fmt, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }

    [HttpGet("customers")]
    [RequirePermission(Permission.ExportCustomers)]
    public async Task<IActionResult> ExportCustomers(
        [FromQuery] string format,
        [FromQuery] string? search,
        [FromQuery] SoftDeleteScope scope,
        [FromQuery] bool? anonymized,
        [FromQuery] bool? marketing,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        CancellationToken cancellationToken)
    {
        var fmt = ParseFormat(format);
        // Documento (CPF/CNPJ) só para Administrator (ADR-045/047).
        var includeDocument = _adminContext.Role == AdminRole.Administrator;
        var filters = new CustomerExportFilters(search, scope, anonymized, marketing, dateFrom, dateTo, includeDocument);
        var result = await _exports.ExportCustomersAsync(filters, fmt, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }

    [HttpGet("products")]
    [RequirePermission(Permission.ExportProducts)]
    public async Task<IActionResult> ExportProducts(
        [FromQuery] string format,
        [FromQuery] string? term,
        [FromQuery] Guid? categoryId,
        [FromQuery] bool? isActive,
        [FromQuery] SoftDeleteScope scope,
        [FromQuery] bool? lowStock,
        [FromQuery] int? lowStockThreshold,
        CancellationToken cancellationToken)
    {
        var fmt = ParseFormat(format);
        var filters = new ProductExportFilters(term, categoryId, isActive, scope, lowStock, lowStockThreshold);
        var result = await _exports.ExportProductsAsync(filters, fmt, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }

    private static ExportFormat ParseFormat(string? format) => (format?.Trim().ToLowerInvariant()) switch
    {
        "csv" => ExportFormat.Csv,
        "xlsx" => ExportFormat.Xlsx,
        _ => throw new ValidationException("Formato de exportação inválido. Use 'csv' ou 'xlsx'."),
    };
}
