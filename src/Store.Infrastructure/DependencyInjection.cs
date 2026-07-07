using Amazon.Runtime;
using Amazon.S3;
using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Abstractions.Services;
using Store.Infrastructure.Email;
using Store.Infrastructure.Events;
using Store.Infrastructure.Options;
using Store.Infrastructure.Persistence;
using Store.Infrastructure.Persistence.Repositories;
using Store.Infrastructure.Security;
using Store.Infrastructure.Services;
using Store.Infrastructure.Services.Imaging;
using Store.Infrastructure.Services.Payments;
using Store.Infrastructure.Services.Resilience;
using Store.Infrastructure.Services.Shipping;
using Store.Infrastructure.Services.Storage;
using Store.Infrastructure.Services.Tracking;
using Store.Infrastructure.Services.Vault;
using Store.Infrastructure.Services.ZipCode;
using ApplicationCommon = Store.Application.Common;

namespace Store.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' não configurada.");

        services.AddDbContext<StoreDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(StoreDbContext).Assembly.FullName)));

        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Observabilidade (ADR-049): correlationId end-to-end via AsyncLocal (HTTP + Worker).
        services.AddSingleton<Observability.CorrelationContext>();
        services.AddSingleton<Store.Application.Abstractions.Observability.ICorrelationContext>(
            sp => sp.GetRequiredService<Observability.CorrelationContext>());

        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IAdminUserRepository, AdminUserRepository>();
        services.AddScoped<IAdminAuditLogRepository, AdminAuditLogRepository>();
        services.AddScoped<IAdminAccessLogRepository, AdminAccessLogRepository>();
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<IWishlistRepository, WishlistRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<ICouponRepository, CouponRepository>();
        services.AddScoped<IOrderStatusHistoryRepository, OrderStatusHistoryRepository>();
        services.AddScoped<IOrderInvoiceRepository, OrderInvoiceRepository>();
        services.AddScoped<IInventoryReservationRepository, InventoryReservationRepository>();
        services.AddScoped<IInventoryMovementRepository, InventoryMovementRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<IEmailTemplateRepository, EmailTemplateRepository>();
        services.AddScoped<IEmailLogRepository, EmailLogRepository>();
        services.AddScoped<ISavedPaymentMethodRepository, SavedPaymentMethodRepository>();
        services.AddScoped<IStoreSettingsRepository, StoreSettingsRepository>();
        services.AddScoped<IPromotionRepository, PromotionRepository>();
        services.AddScoped<ISeoSettingRepository, SeoSettingRepository>();
        services.AddScoped<INewsletterRepository, NewsletterRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IAbandonedCartRecoveryRepository, AbandonedCartRecoveryRepository>();
        services.AddScoped<IAbandonedCartQueryService, AbandonedCartQueryService>();

        // LGPD / Privacidade (ADR-045).
        services.AddScoped<IDataPrivacyRequestRepository, DataPrivacyRequestRepository>();

        // Feature Flags / Kill Switch (ADR-046).
        services.AddScoped<IFeatureFlagRepository, FeatureFlagRepository>();
        services.AddScoped<IMelhorEnvioCredentialRepository, MelhorEnvioCredentialRepository>();

        // Exportação de dados do Admin (ADR-047).
        services.AddScoped<Store.Application.Exports.IAdminExportQueries, Exports.AdminExportQueries>();
        services.AddSingleton<Store.Application.Exports.ICsvExportWriter, Exports.CsvExportWriter>();
        services.AddSingleton<Store.Application.Exports.IExcelExportWriter, Exports.ClosedXmlExportWriter>();

        // Resiliência operacional (ADR-034/035/036).
        services.AddScoped<IOperationalIssueRepository, OperationalIssueRepository>();
        // Central de Alertas Operacionais (ADR-041).
        services.AddScoped<IOperationalAlertRepository, OperationalAlertRepository>();
        services.AddScoped<Store.Application.Operations.IOperationalAlertDetectionQueries, OperationalAlertDetectionQueries>();
        services.AddScoped<IShipmentRepository, ShipmentRepository>();
        services.AddScoped<IProcessedExternalEventRepository, ProcessedExternalEventRepository>();
        services.AddScoped<IIdempotencyGuard, Services.Resilience.IdempotencyGuard>();

        // Reconciliação Financeira / Fechamento (ADR-042).
        services.AddScoped<IFinancialReconciliationRepository, FinancialReconciliationRepository>();
        services.AddScoped<Store.Application.Abstractions.Services.IPaymentReconciliationProvider,
            Services.Finance.FakePaymentReconciliationProvider>();
        services.AddOptions<ApplicationCommon.FinancialReconciliationOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.FinancialReconciliationOptions.SectionName));

        // Job diário de consistência (ADR-043).
        services.AddScoped<Store.Application.Operations.IConsistencyCheckQueries, ConsistencyCheckQueries>();
        services.AddOptions<ApplicationCommon.ConsistencyCheckOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.ConsistencyCheckOptions.SectionName));

        // Idempotência de requisição (ADR-040): IdempotencyRecord + serviço.
        services.AddScoped<IIdempotencyRecordRepository, IdempotencyRecordRepository>();
        services.AddScoped<IIdempotencyService, Services.Resilience.IdempotencyService>();
        services.AddOptions<ApplicationCommon.IdempotencyOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.IdempotencyOptions.SectionName));

        // Resiliência de integrações externas (ADR-039): timeout/retry/backoff/jitter/
        // circuit breaker via Polly v8, configurável por integração ("ExternalIntegrations").
        var externalIntegrations =
            configuration.GetSection(ApplicationCommon.ExternalIntegrationsOptions.SectionName)
                .Get<ApplicationCommon.ExternalIntegrationsOptions>()
            ?? new ApplicationCommon.ExternalIntegrationsOptions();
        services.AddOptions<ApplicationCommon.ExternalIntegrationsOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.ExternalIntegrationsOptions.SectionName));
        services.AddExternalResiliencePipelines(externalIntegrations);
        // Singleton: depende apenas de ResiliencePipelineProvider (singleton) + ILogger.
        services.AddSingleton<IResilienceExecutor, Services.Resilience.ResilienceExecutor>();

        services.AddOptions<ApplicationCommon.AbandonedCartOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.AbandonedCartOptions.SectionName));

        services.AddOptions<ApplicationCommon.AdminLockoutOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.AdminLockoutOptions.SectionName));

        services.AddOptions<ViaCepOptions>()
            .Bind(configuration.GetSection(ViaCepOptions.SectionName));
        services.AddOptions<ShippingOptions>()
            .Bind(configuration.GetSection(ShippingOptions.SectionName));
        services.AddOptions<PaymentGatewayOptions>()
            .Bind(configuration.GetSection(PaymentGatewayOptions.SectionName));
        services.AddOptions<ShippingProviderOptions>()
            .Bind(configuration.GetSection(ShippingProviderOptions.SectionName));
        services.AddOptions<MelhorEnvioOptions>()
            .Bind(configuration.GetSection(MelhorEnvioOptions.SectionName));
        services.AddOptions<ApplicationCommon.SecretProtectionOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.SecretProtectionOptions.SectionName));
        services.AddOptions<ApplicationCommon.ResilienceOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.ResilienceOptions.SectionName));
        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName));
        services.AddOptions<ApplicationCommon.StorageUploadOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.StorageUploadOptions.SectionName));
        services.AddOptions<ApplicationCommon.InventoryReservationOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.InventoryReservationOptions.SectionName));

        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITotpService, TotpService>();

        services.AddHttpClient<IZipCodeService, ViaCepZipCodeService>((sp, client) =>
        {
            var opt = sp.GetRequiredService<IOptions<ViaCepOptions>>().Value;
            client.BaseAddress = new Uri(opt.BaseUrl.EndsWith('/') ? opt.BaseUrl : opt.BaseUrl + "/");
            // ADR-039: o timeout é controlado pela pipeline "zipcode"; o HttpClient
            // fica sem timeout próprio para o retry da pipeline funcionar.
            client.Timeout = Timeout.InfiniteTimeSpan;
        });

        // Frete: seletor (Melhor Envio × interno por flag, ADR-054) + decorator de
        // resiliência/fallback (ADR-039). Scoped porque o caminho Melhor Envio depende
        // do auth service (DbContext/UnitOfWork scoped); o IFeatureFlagService é singleton.
        services.AddSingleton<ConfigurableShippingService>();
        services.AddScoped<Store.Infrastructure.Services.Shipping.MelhorEnvio.MelhorEnvioShippingService>();
        services.AddScoped<IShippingService>(sp => new ResilientShippingService(
            new ShippingServiceSelector(
                sp.GetRequiredService<Store.Application.FeatureFlags.IFeatureFlagService>(),
                sp.GetRequiredService<Store.Infrastructure.Services.Shipping.MelhorEnvio.MelhorEnvioShippingService>(),
                sp.GetRequiredService<ConfigurableShippingService>(),
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ShippingServiceSelector>>()),
            sp.GetRequiredService<IResilienceExecutor>(),
            sp.GetRequiredService<IOptionsMonitor<ApplicationCommon.ExternalIntegrationsOptions>>(),
            sp.GetRequiredService<IOptionsMonitor<ShippingOptions>>(),
            sp.GetRequiredService<Store.Application.FeatureFlags.IFeatureFlagService>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ResilientShippingService>>()));
        // Provider logístico: seletor Melhor Envio × interno por flag (ADR-054). Scoped
        // porque o caminho Melhor Envio depende de order repo/auth service (DbContext scoped).
        services.AddSingleton<FakeShippingProvider>();
        services.AddScoped<Store.Infrastructure.Services.Shipping.MelhorEnvio.MelhorEnvioShippingProvider>();
        services.AddScoped<IShippingProvider>(sp => new ShippingProviderSelector(
            sp.GetRequiredService<Store.Application.FeatureFlags.IFeatureFlagService>(),
            sp.GetRequiredService<Store.Infrastructure.Services.Shipping.MelhorEnvio.MelhorEnvioShippingProvider>(),
            sp.GetRequiredService<FakeShippingProvider>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ShippingProviderSelector>>()));

        // Melhor Envio (ADR-054): proteção de segredos + cliente OAuth tipado + auth service.
        services.AddSingleton<Store.Application.Abstractions.Services.ISecretProtector,
            Store.Infrastructure.Services.Vault.AesGcmSecretProtector>();
        services.AddHttpClient<Store.Infrastructure.Services.Shipping.MelhorEnvio.MelhorEnvioClient>((sp, client) =>
        {
            var opt = sp.GetRequiredService<IOptions<MelhorEnvioOptions>>().Value;
            client.BaseAddress = new Uri(opt.NormalizedBaseUrl + "/");
            client.Timeout = TimeSpan.FromSeconds(opt.TimeoutSeconds);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", opt.UserAgent);
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
        });
        services.AddScoped<Store.Application.Abstractions.Services.IMelhorEnvioAuthService,
            Store.Infrastructure.Services.Shipping.MelhorEnvio.MelhorEnvioAuthService>();
        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();
        services.AddSingleton<ITrackingProvider, FakeTrackingProvider>();

        // ---- Vault (Fase 14, ADR-020) ---------------------------------------
        // Implementação swappable: hoje só Fake. Em prod real, registrar
        // StripeVault/PagarMeVault aqui. PAN/CVV nunca chegam ao domínio.
        services.AddOptions<ApplicationCommon.VaultOptions>()
            .Bind(configuration.GetSection(ApplicationCommon.VaultOptions.SectionName));
        services.AddSingleton<IPaymentMethodVault, FakeAliasVault>();

        // ---- E-mail (Fase 13 + Resend) ---------------------------------------
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
        // Mesma seção do appsettings também alimenta as opções da Application.
        services.AddOptions<Store.Application.Notifications.EmailNotificationOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName));

        services.AddSingleton<IEmailTemplateRenderer, EmailTemplateRenderer>();

        // Marca white-label: defaults de ambiente (seção "Branding") + override
        // persistido (admin) via IStoreBrandingProvider; composição do layout mestre.
        services.AddOptions<Store.Application.Notifications.StoreBrandingOptions>()
            .Bind(configuration.GetSection(Store.Application.Notifications.StoreBrandingOptions.SectionName));
        services.AddScoped<IStoreBrandingProvider, StoreBrandingProvider>();
        services.AddSingleton<IHtmlEmailComposer, HtmlEmailComposer>();

        // Dispatcher (cria EmailLog Pending + enfileira) — usado por toda a app.
        services.AddScoped<IEmailDispatcher, HangfireEmailDispatcher>();
        // Job processado pelo Worker (resolvido via DI no Hangfire server).
        services.AddScoped<SendEmailJob>();

        // Provider concreto: Fake (default) ou Resend (HttpClientFactory).
        var emailOptions = configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
        if (emailOptions.IsResend)
        {
            services.AddHttpClient<IEmailProvider, ResendEmailProvider>((sp, client) =>
            {
                var opt = sp.GetRequiredService<IOptions<EmailOptions>>().Value;
                var baseUrl = opt.Resend.BaseUrl.TrimEnd('/') + "/";
                client.BaseAddress = new Uri(baseUrl);
                client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", opt.Resend.ApiKey);
                // ADR-039: timeout controlado pela pipeline "email"; HttpClient sem timeout próprio.
                client.Timeout = Timeout.InfiniteTimeSpan;
            });
        }
        else
        {
            services.AddScoped<IEmailProvider, FakeEmailProvider>();
        }

        services.AddHostedService<EmailTemplateSeedHostedService>();

        services.AddSingleton<IImageProcessor, ImageSharpImageProcessor>();
        RegisterFileStorage(services, configuration);

        return services;
    }

    public static IHealthChecksBuilder AddInfrastructureHealthChecks(this IHealthChecksBuilder builder) =>
        builder.AddCheck<LocalStorageHealthCheck>(
            name: "storage-local",
            tags: new[] { "ready", "storage" });

    private static void RegisterFileStorage(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(StorageOptions.SectionName);
        var options = section.Get<StorageOptions>() ?? new StorageOptions();

        // ADR-039: o provider concreto é registrado por tipo e exposto via decorator
        // de resiliência (timeout/retry no upload/delete). GetPublicUrl é pass-through.
        switch (options.Provider)
        {
            case StorageProvider.CloudflareR2:
                RegisterR2(services, options.R2);
                services.AddSingleton<IFileStorageProvider>(sp => new Services.Storage.ResilientFileStorageProvider(
                    sp.GetRequiredService<CloudflareR2StorageProvider>(),
                    sp.GetRequiredService<IResilienceExecutor>()));
                break;

            case StorageProvider.AzureBlob:
                if (string.IsNullOrWhiteSpace(options.AzureConnectionString))
                    throw new InvalidOperationException(
                        "Storage:Provider=AzureBlob exige Storage:AzureConnectionString.");

                services.AddSingleton(_ => new BlobServiceClient(options.AzureConnectionString));
                services.AddSingleton<AzureBlobFileStorageProvider>();
                services.AddSingleton<IFileStorageProvider>(sp => new Services.Storage.ResilientFileStorageProvider(
                    sp.GetRequiredService<AzureBlobFileStorageProvider>(),
                    sp.GetRequiredService<IResilienceExecutor>()));
                break;

            default:
                services.AddSingleton<LocalFileStorageProvider>();
                services.AddSingleton<IFileStorageProvider>(sp => new Services.Storage.ResilientFileStorageProvider(
                    sp.GetRequiredService<LocalFileStorageProvider>(),
                    sp.GetRequiredService<IResilienceExecutor>()));
                break;
        }
    }

    private static void RegisterR2(IServiceCollection services, R2Options r2)
    {
        if (string.IsNullOrWhiteSpace(r2.AccountId)
            || string.IsNullOrWhiteSpace(r2.AccessKeyId)
            || string.IsNullOrWhiteSpace(r2.SecretAccessKey)
            || string.IsNullOrWhiteSpace(r2.BucketName)
            || string.IsNullOrWhiteSpace(r2.PublicBaseUrl))
        {
            throw new InvalidOperationException(
                "Storage:Provider=CloudflareR2 exige Storage:R2:AccountId, AccessKeyId, SecretAccessKey, BucketName e PublicBaseUrl.");
        }

        services.AddSingleton<IAmazonS3>(_ =>
        {
            var config = new AmazonS3Config
            {
                ServiceURL = r2.ServiceUrl,
                ForcePathStyle = true,
                // R2 não usa região, mas o SDK exige uma; "auto" é o padrão R2.
                AuthenticationRegion = "auto",
            };
            var credentials = new BasicAWSCredentials(r2.AccessKeyId, r2.SecretAccessKey);
            return new AmazonS3Client(credentials, config);
        });
        // Tipo concreto; o IFileStorageProvider exposto é o decorator resiliente.
        services.AddSingleton<CloudflareR2StorageProvider>();
    }
}
