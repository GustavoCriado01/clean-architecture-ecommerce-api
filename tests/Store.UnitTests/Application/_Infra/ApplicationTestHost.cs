using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Store.Application;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Abstractions.Services;
using Store.Domain.Admin;

namespace Store.UnitTests.Application._Infra;

internal sealed class ApplicationTestHost : IDisposable
{
    public static readonly DateTime FixedUtcNow = new(2026, 5, 11, 12, 0, 0, DateTimeKind.Utc);

    private readonly ServiceProvider _provider;

    public IProductRepository Products { get; }
    public ICategoryRepository Categories { get; }
    public ICustomerRepository Customers { get; }
    public IAdminUserRepository AdminUsers { get; }
    public IAdminAuditLogRepository AdminAuditLogs { get; }
    public IAdminAuditContext AdminAuditContext { get; }
    public IAdminAccessLogRepository AdminAccessLogs { get; }
    public IAdminAccessContext AdminAccessContext { get; }
    public ICartRepository Carts { get; }
    public IAbandonedCartRecoveryRepository AbandonedCartRecoveries { get; }
    public IAbandonedCartQueryService AbandonedCartQuery { get; }
    public IWishlistRepository Wishlist { get; }
    public IOrderRepository Orders { get; }
    public IOrderInvoiceRepository Invoices { get; }
    public IInventoryReservationRepository Reservations { get; }
    public IInventoryMovementRepository Movements { get; }
    public IDashboardRepository Dashboard { get; }
    public IPaymentRepository Payments { get; }
    public ICouponRepository Coupons { get; }
    public ISavedPaymentMethodRepository SavedPaymentMethods { get; }
    public IOperationalIssueRepository OperationalIssues { get; }
    public IOperationalAlertRepository OperationalAlerts { get; }
    public IFinancialReconciliationRepository FinancialReconciliation { get; }
    public IDataPrivacyRequestRepository DataPrivacyRequests { get; }
    public IFeatureFlagRepository FeatureFlags { get; }
    public IPaymentReconciliationProvider ReconciliationProvider { get; }
    public Store.Application.Operations.IConsistencyCheckQueries ConsistencyQueries { get; }
    public Store.Application.Operations.IOperationalAlertDetectionQueries AlertDetectionQueries { get; }
    public IShipmentRepository Shipments { get; }
    public IReviewRepository Reviews { get; }
    public IProcessedExternalEventRepository ProcessedEvents { get; }
    public IShippingProvider ShippingProvider { get; }
    public IIdempotencyGuard Idempotency { get; }
    public IUnitOfWork UnitOfWork { get; }
    public ICurrentUserService CurrentUser { get; }
    public IDateTimeProvider Clock { get; }
    public IFileStorageProvider Storage { get; }
    public IImageProcessor ImageProcessor { get; }
    public IPaymentGateway PaymentGateway { get; }
    public IPaymentMethodVault Vault { get; }
    public IShippingService Shipping { get; }
    public IZipCodeService ZipCode { get; }
    public IPasswordHasher PasswordHasher { get; }
    public IEmailDispatcher EmailDispatcher { get; }
    public IResilienceExecutor Resilience { get; }
    public IIdempotencyService IdempotencyService { get; }
    public IIdempotencyContext IdempotencyContext { get; }

    public ApplicationTestHost()
    {
        Products = Substitute.For<IProductRepository>();
        Categories = Substitute.For<ICategoryRepository>();
        Customers = Substitute.For<ICustomerRepository>();
        AdminUsers = Substitute.For<IAdminUserRepository>();
        AdminAuditLogs = Substitute.For<IAdminAuditLogRepository>();
        // Por padrão o ator é um Administrator autenticado → a auditoria registra.
        AdminAuditContext = Substitute.For<IAdminAuditContext>();
        AdminAuditContext.IsAdmin.Returns(true);
        AdminAuditContext.AdminUserId.Returns(Guid.NewGuid());
        AdminAuditContext.Role.Returns(AdminRole.Administrator);
        AdminAuditContext.Name.Returns("Test Admin");
        AdminAuditContext.Email.Returns("admin@test.local");
        AdminAccessLogs = Substitute.For<IAdminAccessLogRepository>();
        AdminAccessContext = Substitute.For<IAdminAccessContext>();
        Carts = Substitute.For<ICartRepository>();
        AbandonedCartRecoveries = Substitute.For<IAbandonedCartRecoveryRepository>();
        AbandonedCartQuery = Substitute.For<IAbandonedCartQueryService>();
        AbandonedCartQuery
            .GetEligibleAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EligibleAbandonedCart>)Array.Empty<EligibleAbandonedCart>());
        Wishlist = Substitute.For<IWishlistRepository>();
        Wishlist
            .GetFavoritedProductIdsAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlySet<Guid>)new HashSet<Guid>());
        Orders = Substitute.For<IOrderRepository>();
        Invoices = Substitute.For<IOrderInvoiceRepository>();
        Reviews = Substitute.For<IReviewRepository>();
        Reviews
            .GetAggregatesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyDictionary<Guid, ReviewAggregate>)new Dictionary<Guid, ReviewAggregate>());
        Reservations = Substitute.For<IInventoryReservationRepository>();
        Reservations
            .GetActiveReservedQuantityAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(0);
        Reservations
            .GetActiveReservedQuantitiesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyDictionary<Guid, int>)new Dictionary<Guid, int>());
        Reservations
            .GetByOrderIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Store.Domain.Inventory.InventoryReservation>)new List<Store.Domain.Inventory.InventoryReservation>());
        Movements = Substitute.For<IInventoryMovementRepository>();
        Dashboard = Substitute.For<IDashboardRepository>();
        Payments = Substitute.For<IPaymentRepository>();
        // Emula persistência: após Add(payment), GetByIdAsync passa a devolvê-lo
        // (o fluxo de aprovação salva o pagamento Pending e o recarrega por id).
        Payments.When(p => p.Add(Arg.Any<Store.Domain.Payments.Payment>())).Do(ci =>
        {
            var payment = ci.Arg<Store.Domain.Payments.Payment>();
            Payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        });
        Coupons = Substitute.For<ICouponRepository>();
        SavedPaymentMethods = Substitute.For<ISavedPaymentMethodRepository>();
        SavedPaymentMethods
            .ListByCustomerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Store.Domain.Payments.SavedPaymentMethod>());
        OperationalIssues = Substitute.For<IOperationalIssueRepository>();
        OperationalIssues
            .GetOpenByOrderAndTypeAsync(Arg.Any<Guid>(), Arg.Any<Store.Domain.Operations.OperationalIssueType>(), Arg.Any<CancellationToken>())
            .Returns((Store.Domain.Operations.OrderOperationalIssue?)null);
        OperationalAlerts = Substitute.For<IOperationalAlertRepository>();
        FinancialReconciliation = Substitute.For<IFinancialReconciliationRepository>();
        DataPrivacyRequests = Substitute.For<IDataPrivacyRequestRepository>();
        FeatureFlags = Substitute.For<IFeatureFlagRepository>();
        FeatureFlags.ListAsync(Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Store.Domain.Configuration.FeatureFlag>)Array.Empty<Store.Domain.Configuration.FeatureFlag>());
        ReconciliationProvider = Substitute.For<IPaymentReconciliationProvider>();
        ReconciliationProvider.Provider.Returns("Fake");
        ReconciliationProvider
            .GetPaymentsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<ExternalPaymentReconciliationRecord>)Array.Empty<ExternalPaymentReconciliationRecord>());
        ConsistencyQueries = Substitute.For<Store.Application.Operations.IConsistencyCheckQueries>();
        ConsistencyQueries.GetOrphanReservationOrdersAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Store.Application.Operations.OrphanReservationCandidate>)Array.Empty<Store.Application.Operations.OrphanReservationCandidate>());
        ConsistencyQueries.GetTerminalOrdersWithApprovedPaymentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Store.Application.Operations.TerminalOrderPaymentCandidate>)Array.Empty<Store.Application.Operations.TerminalOrderPaymentCandidate>());
        ConsistencyQueries.GetDuplicateActivePaymentOrdersAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Store.Application.Operations.DuplicatePaymentCandidate>)Array.Empty<Store.Application.Operations.DuplicatePaymentCandidate>());
        ConsistencyQueries.GetManualReviewStaleOrdersAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Store.Application.Operations.ManualReviewStaleCandidate>)Array.Empty<Store.Application.Operations.ManualReviewStaleCandidate>());
        ConsistencyQueries.GetConsumedReservationsWithoutMovementAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Store.Application.Operations.MissingMovementCandidate>)Array.Empty<Store.Application.Operations.MissingMovementCandidate>());
        AlertDetectionQueries = Substitute.For<Store.Application.Operations.IOperationalAlertDetectionQueries>();
        AlertDetectionQueries.GetOpenIssuesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Store.Application.Operations.OpenIssueCandidate>)Array.Empty<Store.Application.Operations.OpenIssueCandidate>());
        Shipments = Substitute.For<IShipmentRepository>();
        Shipments
            .GetByOrderIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Store.Domain.Shipping.Shipment?)null);
        ProcessedEvents = Substitute.For<IProcessedExternalEventRepository>();
        Idempotency = Substitute.For<IIdempotencyGuard>();
        Idempotency
            .HasProcessedAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        ShippingProvider = Substitute.For<IShippingProvider>();
        ShippingProvider
            .CreateShipmentAsync(Arg.Any<Guid>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new ShipmentCreationResult(true, $"SHIP-{Guid.NewGuid():N}", "BR123FK", null));
        ShippingProvider
            .CancelShipmentAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ShipmentCancelResult(true, null));
        UnitOfWork = Substitute.For<IUnitOfWork>();
        CurrentUser = Substitute.For<ICurrentUserService>();
        Clock = Substitute.For<IDateTimeProvider>();
        Clock.UtcNow.Returns(FixedUtcNow);
        Clock.OffsetUtcNow.Returns(new DateTimeOffset(FixedUtcNow));
        Storage = Substitute.For<IFileStorageProvider>();
        ImageProcessor = Substitute.For<IImageProcessor>();
        PaymentGateway = Substitute.For<IPaymentGateway>();
        // Estorno bem-sucedido por padrão (testes de RefundFailed sobrescrevem).
        PaymentGateway
            .RefundAsync(Arg.Any<string?>(), Arg.Any<Store.Domain.ValueObjects.Money>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentRefundResult(true, $"RFND-{Guid.NewGuid():N}", null));
        // Reconciliação (ADR-039): por padrão, provider ainda sem desfecho.
        PaymentGateway
            .GetPaymentStatusAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentInquiryResult(PaymentInquiryStatus.Pending));
        Vault = Substitute.For<IPaymentMethodVault>();
        Vault
            .RegisterCardAsync(Arg.Any<CardRegistration>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var card = ci.Arg<CardRegistration>();
                var digits = new string(card.CardNumber.Where(char.IsDigit).ToArray());
                var last4 = digits.Length >= 4 ? digits[^4..] : digits;
                return new VaultRegistrationResult(
                    $"tok_fake_{Guid.NewGuid():N}",
                    "Visa",
                    last4);
            });
        Vault
            .ChargeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Store.Domain.ValueObjects.Money>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new VaultChargeResult(true, null));
        Shipping = Substitute.For<IShippingService>();
        ZipCode = Substitute.For<IZipCodeService>();
        PasswordHasher = Substitute.For<IPasswordHasher>();
        // Default fake hasher: hash → "hashed:<plain>"; verify → reverse match.
        PasswordHasher.Hash(Arg.Any<string>()).Returns(ci => $"hashed:{ci.Arg<string>()}");
        PasswordHasher
            .Verify(Arg.Any<string>(), Arg.Any<string>())
            .Returns(ci => ci.ArgAt<string>(1) == $"hashed:{ci.ArgAt<string>(0)}");
        EmailDispatcher = Substitute.For<IEmailDispatcher>();
        Resilience = new PassthroughResilienceExecutor();
        IdempotencyService = new NoopIdempotencyService();
        IdempotencyContext = new NullIdempotencyContext();

        // ExecuteInTransactionAsync<Guid> (usado no CreateOrder) apenas invoca a operação.
        UnitOfWork
            .ExecuteInTransactionAsync(Arg.Any<Func<CancellationToken, Task<Guid>>>(), Arg.Any<CancellationToken>())
            .Returns(ci => ci.Arg<Func<CancellationToken, Task<Guid>>>()(ci.Arg<CancellationToken>()));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Products);
        services.AddSingleton(Reviews);
        services.AddSingleton(Categories);
        services.AddSingleton(Customers);
        services.AddSingleton(AdminUsers);
        services.AddSingleton(AdminAuditLogs);
        services.AddSingleton(AdminAuditContext);
        services.AddSingleton(AdminAccessLogs);
        services.AddSingleton(AdminAccessContext);
        services.AddSingleton(Carts);
        services.AddSingleton(AbandonedCartRecoveries);
        services.AddSingleton(AbandonedCartQuery);
        services.AddSingleton(Wishlist);
        services.AddSingleton(Orders);
        services.AddSingleton(Invoices);
        services.AddSingleton(Reservations);
        services.AddSingleton(Movements);
        services.AddSingleton(Dashboard);
        services.AddSingleton(Payments);
        services.AddSingleton(Coupons);
        services.AddSingleton(SavedPaymentMethods);
        services.AddSingleton(OperationalIssues);
        services.AddSingleton(OperationalAlerts);
        services.AddSingleton(FinancialReconciliation);
        services.AddSingleton(DataPrivacyRequests);
        services.AddSingleton(FeatureFlags);
        services.AddSingleton(ReconciliationProvider);
        services.AddSingleton(ConsistencyQueries);
        services.AddSingleton(AlertDetectionQueries);
        services.AddSingleton(Shipments);
        services.AddSingleton(ProcessedEvents);
        services.AddSingleton(ShippingProvider);
        services.AddSingleton(Idempotency);
        services.AddSingleton(UnitOfWork);
        services.AddSingleton(CurrentUser);
        services.AddSingleton(Clock);
        services.AddSingleton(Storage);
        services.AddSingleton(ImageProcessor);
        services.AddSingleton(PaymentGateway);
        services.AddSingleton(Vault);
        services.AddSingleton(Shipping);
        services.AddSingleton(ZipCode);
        services.AddSingleton(PasswordHasher);
        services.AddSingleton(EmailDispatcher);
        services.AddSingleton(Resilience);
        services.AddSingleton(IdempotencyService);
        services.AddSingleton(IdempotencyContext);

        services.AddOptions<Store.Application.Common.StorageUploadOptions>();

        services.AddApplication();

        _provider = services.BuildServiceProvider();
    }

    public ICommandHandler<TCommand> CommandHandler<TCommand>() where TCommand : ICommand
        => _provider.GetRequiredService<ICommandHandler<TCommand>>();

    public ICommandHandler<TCommand, TResponse> CommandHandler<TCommand, TResponse>() where TCommand : ICommand<TResponse>
        => _provider.GetRequiredService<ICommandHandler<TCommand, TResponse>>();

    public IQueryHandler<TQuery, TResponse> QueryHandler<TQuery, TResponse>() where TQuery : IQuery<TResponse>
        => _provider.GetRequiredService<IQueryHandler<TQuery, TResponse>>();

    public IValidator<T> Validator<T>() => _provider.GetRequiredService<IValidator<T>>();

    public T Resolve<T>() where T : notnull => _provider.GetRequiredService<T>();

    public void Dispose() => _provider.Dispose();
}
