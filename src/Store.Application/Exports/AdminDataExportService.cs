using FluentValidation;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;

namespace Store.Application.Exports;

internal sealed class AdminDataExportService : IAdminDataExportService
{
    private const string CsvContentType = "text/csv";
    private const string XlsxContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly IAdminExportQueries _queries;
    private readonly ICsvExportWriter _csv;
    private readonly IExcelExportWriter _xlsx;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly AdminExportOptions _options;

    public AdminDataExportService(
        IAdminExportQueries queries,
        ICsvExportWriter csv,
        IExcelExportWriter xlsx,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IOptions<AdminExportOptions> options)
    {
        _queries = queries;
        _csv = csv;
        _xlsx = xlsx;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options.Value;
    }

    // ---- Pedidos ----------------------------------------------------------

    public async Task<ExportResult> ExportOrdersAsync(
        OrderExportFilters filters, ExportFormat format, CancellationToken cancellationToken)
    {
        EnsureEnabled();

        // Pedidos EXIGEM período (ADR-047) e período ≤ máximo configurado.
        if (filters.DateFrom is null || filters.DateTo is null)
            throw new ValidationException("Informe o período inicial e final para exportar pedidos.");
        if (filters.DateTo < filters.DateFrom)
            throw new ValidationException("O período final não pode ser anterior ao inicial.");
        if ((filters.DateTo.Value - filters.DateFrom.Value).TotalDays > _options.MaxOrderExportPeriodDays)
            throw new ValidationException(
                $"O período máximo de exportação de pedidos é de {_options.MaxOrderExportPeriodDays} dias.");

        var rows = await _queries.QueryOrdersAsync(filters, _options.MaxRowsOrders + 1, cancellationToken);
        EnsureWithinLimit(rows.Count, _options.MaxRowsOrders);

        string[] headers =
        {
            "Número", "Data do pedido", "Status do pedido", "Status do pagamento", "Status do frete",
            "Cliente", "E-mail", "Cliente anonimizado", "Subtotal", "Desconto", "Frete", "Total",
            "Método de pagamento", "Provider", "ID externo do pagamento", "Cupom", "Qtde de itens",
            "Cidade", "Estado", "Rastreio", "Tem issue operacional",
        };
        IEnumerable<object?[]> data = rows.Select(r => new object?[]
        {
            r.OrderNumber, r.CreatedAt, r.OrderStatus, r.PaymentStatus, r.ShipmentStatus,
            r.CustomerName, r.CustomerEmail, YesNo(r.CustomerAnonymized), r.Subtotal, r.Discount,
            r.ShippingCost, r.Total, r.PaymentMethod, r.PaymentProvider, r.ExternalPaymentId,
            r.CouponCode, r.ItemCount, r.City, r.State, r.TrackingCode, YesNo(r.HasOperationalIssue),
        });

        var baseName = $"pedidos_{filters.DateFrom:yyyy-MM-dd}_{filters.DateTo:yyyy-MM-dd}";
        var result = Build("Pedidos", headers, data, format, baseName, rows.Count);

        await AuditAsync(
            AuditedEntityType.Order, "Pedidos", format, rows.Count, containedPersonalData: true,
            metadata: new { filters.DateFrom, filters.DateTo, status = filters.Status?.ToString(), filters.OrderNumber },
            cancellationToken);

        return result;
    }

    // ---- Clientes ---------------------------------------------------------

    public async Task<ExportResult> ExportCustomersAsync(
        CustomerExportFilters filters, ExportFormat format, CancellationToken cancellationToken)
    {
        EnsureEnabled();

        var rows = await _queries.QueryCustomersAsync(filters, _options.MaxRowsCustomers + 1, cancellationToken);
        EnsureWithinLimit(rows.Count, _options.MaxRowsCustomers);

        // A coluna Documento só existe quando o ator é Administrator (ADR-045/047).
        var headers = new List<string>
        {
            "Id", "Nome", "E-mail", "Telefone",
        };
        if (filters.IncludeDocument) headers.Add("Documento");
        headers.AddRange(new[]
        {
            "Removido", "Anonimizado", "Marketing", "Aceite de marketing", "Aceite de termos",
            "Aceite de política", "Cadastrado em", "Qtde de pedidos",
        });

        IEnumerable<object?[]> data = rows.Select(r =>
        {
            var cells = new List<object?> { r.Id, r.Name, r.Email, r.Phone };
            if (filters.IncludeDocument) cells.Add(r.Document);
            cells.AddRange(new object?[]
            {
                YesNo(r.IsDeleted), YesNo(r.IsAnonymized), YesNo(r.AcceptsMarketing),
                r.MarketingConsentAcceptedAt, r.TermsAcceptedAt, r.PrivacyPolicyAcceptedAt,
                r.CreatedAt, r.OrdersCount,
            });
            return cells.ToArray();
        });

        var baseName = $"clientes_{_clock.UtcNow:yyyy-MM-dd}";
        var result = Build("Clientes", headers.ToArray(), data, format, baseName, rows.Count);

        await AuditAsync(
            AuditedEntityType.Customer, "Clientes", format, rows.Count, containedPersonalData: true,
            metadata: new { filters.Search, scope = filters.Scope.ToString(), filters.Anonymized, filters.Marketing, filters.IncludeDocument },
            cancellationToken);

        return result;
    }

    // ---- Produtos ---------------------------------------------------------

    public async Task<ExportResult> ExportProductsAsync(
        ProductExportFilters filters, ExportFormat format, CancellationToken cancellationToken)
    {
        EnsureEnabled();

        var rows = await _queries.QueryProductsAsync(filters, _options.MaxRowsProducts + 1, cancellationToken);
        EnsureWithinLimit(rows.Count, _options.MaxRowsProducts);

        string[] headers =
        {
            "Id", "Nome", "SKU", "Categoria", "Ativo", "Removido", "Preço", "Preço promocional",
            "Estoque", "Reservado", "Disponível",
        };
        IEnumerable<object?[]> data = rows.Select(r => new object?[]
        {
            r.Id, r.Name, r.Sku, r.Category, YesNo(r.IsActive), YesNo(r.IsDeleted), r.Price,
            r.PromotionalPrice, r.Stock, r.ReservedStock, r.AvailableStock,
        });

        var baseName = $"produtos_{_clock.UtcNow:yyyy-MM-dd}";
        var result = Build("Produtos", headers, data, format, baseName, rows.Count);

        await AuditAsync(
            AuditedEntityType.Product, "Produtos", format, rows.Count, containedPersonalData: false,
            metadata: new { filters.Term, categoryId = filters.CategoryId, filters.IsActive, scope = filters.Scope.ToString(), filters.LowStockOnly },
            cancellationToken);

        return result;
    }

    // ---- Infra ------------------------------------------------------------

    private void EnsureEnabled()
    {
        if (!_options.Enabled) throw new ExportDisabledException();
    }

    private static void EnsureWithinLimit(int count, int max)
    {
        if (count > max) throw new ExportLimitExceededException(max);
    }

    private ExportResult Build(
        string sheetName, string[] headers, IEnumerable<object?[]> rows,
        ExportFormat format, string baseFileName, int rowCount)
    {
        return format switch
        {
            ExportFormat.Csv => new ExportResult(
                _csv.Write(headers, rows, new CsvWriteOptions(_options.CsvDelimiter, _options.IncludeUtf8Bom)),
                $"{baseFileName}.csv", CsvContentType, rowCount),
            ExportFormat.Xlsx => new ExportResult(
                _xlsx.Write(sheetName, headers, rows),
                $"{baseFileName}.xlsx", XlsxContentType, rowCount),
            _ => throw new ValidationException("Formato de exportação inválido. Use csv ou xlsx."),
        };
    }

    private async Task AuditAsync(
        AuditedEntityType entityType, string label, ExportFormat format, int rowCount,
        bool containedPersonalData, object metadata, CancellationToken cancellationToken)
    {
        await _audit.LogAsync(
            AdminAuditAction.DataExported,
            entityType,
            entityId: null,
            entityDisplayName: label,
            description: $"Exportação de {label} ({format}) — {rowCount} linha(s).",
            metadata: new { format = format.ToString(), rowCount, containedPersonalData, filters = metadata },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static string YesNo(bool value) => value ? "Sim" : "Não";
}
