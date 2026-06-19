using FluentValidation;
using Mapster;
using Microsoft.Extensions.DependencyInjection;
using Store.Application.Abstractions.Messaging;
using Store.Application.Notifications;
using Store.Application.Orders.Services;
using Store.Application.Reports;

namespace Store.Application;

public static class DependencyInjection
{
    private static int _mappingScanned;

    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        // GlobalSettings é estático e o Scan reaplica os IRegister chamando .Map().
        // Após o primeiro Adapt (que compila a config), reescanear lança
        // "TypeAdapter.Adapt was already called". Como o registro é global, basta
        // escanear uma única vez por processo (em testes, AddApplication roda por host).
        if (Interlocked.Exchange(ref _mappingScanned, 1) == 0)
            TypeAdapterConfig.GlobalSettings.Scan(assembly);

        // Defaults — o binding com appsettings é feito em Store.Infrastructure
        // (mesma seção "Email") via AddOptions<EmailNotificationOptions>.
        services.AddOptions<EmailNotificationOptions>();

        services.AddScoped<Store.Application.Abstractions.Auditing.IAdminAuditLogger, Store.Application.Auditing.AdminAuditLogger>();
        services.AddScoped<Store.Application.Abstractions.Auditing.IAdminAccessLogger, Store.Application.Auditing.AdminAccessLogger>();
        services.AddOptions<Common.AdminLockoutOptions>();

        services.AddScoped<Store.Application.Inventory.IInventoryReservationService, Store.Application.Inventory.InventoryReservationService>();
        services.AddScoped<Store.Application.Inventory.IInventoryMovementService, Store.Application.Inventory.InventoryMovementService>();
        services.AddOptions<Store.Application.Common.InventoryReservationOptions>();

        // Resiliência operacional (ADR-034/035/036): issues, estorno resiliente,
        // aprovação unificada de pagamento e ciclo de vida do frete.
        services.AddScoped<Store.Application.Operations.IOperationalIssueService, Store.Application.Operations.OperationalIssueService>();
        services.AddScoped<Store.Application.Payments.Services.IPaymentRefundService, Store.Application.Payments.Services.PaymentRefundService>();
        services.AddScoped<Store.Application.Payments.Services.IPaymentApprovalService, Store.Application.Payments.Services.PaymentApprovalService>();
        services.AddScoped<Store.Application.Shipping.IShipmentService, Store.Application.Shipping.ShipmentService>();
        services.AddScoped<Store.Application.Operations.IResilienceMaintenanceService, Store.Application.Operations.ResilienceMaintenanceService>();
        services.AddScoped<Store.Application.Idempotency.IIdempotencyMaintenanceService, Store.Application.Idempotency.IdempotencyMaintenanceService>();
        services.AddOptions<Store.Application.Common.ResilienceOptions>();

        // Central de Alertas Operacionais (ADR-041).
        services.AddScoped<Store.Application.Operations.IOperationalAlertService, Store.Application.Operations.OperationalAlertService>();
        services.AddScoped<Store.Application.Operations.IOperationalAlertDetectionService, Store.Application.Operations.OperationalAlertDetectionService>();
        services.AddOptions<Store.Application.Common.OperationalAlertsOptions>();

        // Reconciliação Financeira / Fechamento (ADR-042).
        services.AddScoped<Store.Application.Finance.IFinancialReconciliationService, Store.Application.Finance.FinancialReconciliationService>();
        services.AddOptions<Store.Application.Common.FinancialReconciliationOptions>();

        // Job diário de consistência (ADR-043).
        services.AddScoped<Store.Application.Operations.IConsistencyCheckService, Store.Application.Operations.ConsistencyCheckService>();
        services.AddOptions<Store.Application.Common.ConsistencyCheckOptions>();

        services.AddScoped<ILowStockReportService, LowStockReportService>();
        services.AddScoped<ICommercialSummaryService, CommercialSummaryService>();
        // BUGFIX SPRINT — fonte única da regra "cancel → refund automático".
        services.AddScoped<IOrderCancellationService, OrderCancellationService>();

        // Recuperação de carrinho abandonado (motor orquestrável; o Worker dispara).
        services.AddScoped<Abstractions.Services.IAbandonedCartRecoveryService, Carts.Recovery.AbandonedCartRecoveryService>();
        services.AddOptions<Common.AbandonedCartOptions>();

        // LGPD / Privacidade (ADR-045).
        services.AddScoped<Privacy.ICustomerAnonymizationService, Privacy.CustomerAnonymizationService>();
        services.AddOptions<Common.PrivacyOptions>();

        // Feature Flags / Kill Switch (ADR-046). Serviço singleton (cache em memória,
        // resolve o repo scoped por demanda); seeder scoped.
        services.AddSingleton<FeatureFlags.IFeatureFlagService, FeatureFlags.FeatureFlagService>();
        services.AddScoped<FeatureFlags.IFeatureFlagSeeder, FeatureFlags.FeatureFlagSeeder>();
        services.AddOptions<Common.FeatureFlagOptions>();

        // Exportação de dados do Admin (ADR-047).
        services.AddScoped<Exports.IAdminDataExportService, Exports.AdminDataExportService>();
        services.AddOptions<Common.AdminExportOptions>();

        RegisterHandlers(services, assembly);

        return services;
    }

    private static void RegisterHandlers(IServiceCollection services, System.Reflection.Assembly assembly)
    {
        var openInterfaces = new[]
        {
            typeof(ICommandHandler<>),
            typeof(ICommandHandler<,>),
            typeof(IQueryHandler<,>),
            typeof(IDomainEventHandler<>),
        };

        var implementations = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .ToArray();

        foreach (var implementation in implementations)
        {
            var handlerInterfaces = implementation.GetInterfaces()
                .Where(i => i.IsGenericType && openInterfaces.Contains(i.GetGenericTypeDefinition()));

            foreach (var handlerInterface in handlerInterfaces)
                services.AddScoped(handlerInterface, implementation);
        }
    }
}
