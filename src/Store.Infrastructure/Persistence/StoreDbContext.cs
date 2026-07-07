using Microsoft.EntityFrameworkCore;
using Store.Domain.Admin;
using Store.Domain.Auditing;
using Store.Domain.Carts;
using Store.Domain.Categories;
using Store.Domain.Coupons;
using Store.Domain.Customers;
using Store.Domain.Emails;
using Store.Domain.Finance;
using Store.Domain.Idempotency;
using Store.Domain.Inventory;
using Store.Domain.Invoices;
using Store.Domain.Operations;
using Store.Domain.Orders;
using Store.Domain.Payments;
using Store.Domain.Products;
using Store.Domain.Settings;
using Store.Domain.Shipping;

namespace Store.Infrastructure.Persistence;

public class StoreDbContext : DbContext
{
    public StoreDbContext(DbContextOptions<StoreDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();
    public DbSet<AdminAccessLog> AdminAccessLogs => Set<AdminAccessLog>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<AbandonedCartRecovery> AbandonedCartRecoveries => Set<AbandonedCartRecovery>();
    public DbSet<CustomerWishlistItem> WishlistItems => Set<CustomerWishlistItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderInvoice> OrderInvoices => Set<OrderInvoice>();
    public DbSet<InventoryReservation> InventoryReservations => Set<InventoryReservation>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<OrderStatusHistoryEntry> OrderStatusHistory => Set<OrderStatusHistoryEntry>();
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();
    public DbSet<EmailLog> EmailLogs => Set<EmailLog>();
    public DbSet<SavedPaymentMethod> SavedPaymentMethods => Set<SavedPaymentMethod>();
    public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();
    public DbSet<OrderOperationalIssue> OrderOperationalIssues => Set<OrderOperationalIssue>();
    public DbSet<OperationalAlert> OperationalAlerts => Set<OperationalAlert>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<ProcessedExternalEvent> ProcessedExternalEvents => Set<ProcessedExternalEvent>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<FinancialReconciliationRun> FinancialReconciliationRuns => Set<FinancialReconciliationRun>();
    public DbSet<FinancialReconciliationItem> FinancialReconciliationItems => Set<FinancialReconciliationItem>();
    public DbSet<Store.Domain.Privacy.DataPrivacyRequest> DataPrivacyRequests => Set<Store.Domain.Privacy.DataPrivacyRequest>();
    public DbSet<Store.Domain.Configuration.FeatureFlag> FeatureFlags => Set<Store.Domain.Configuration.FeatureFlag>();
    public DbSet<Store.Domain.Promotions.StorefrontBanner> StorefrontBanners => Set<Store.Domain.Promotions.StorefrontBanner>();
    public DbSet<Store.Domain.Promotions.FeaturedProduct> FeaturedProducts => Set<Store.Domain.Promotions.FeaturedProduct>();
    public DbSet<Store.Domain.Seo.SeoSetting> SeoSettings => Set<Store.Domain.Seo.SeoSetting>();
    public DbSet<Store.Domain.Newsletter.NewsletterSubscriber> NewsletterSubscribers => Set<Store.Domain.Newsletter.NewsletterSubscriber>();
    public DbSet<Store.Domain.Reviews.ProductReview> ProductReviews => Set<Store.Domain.Reviews.ProductReview>();
    public DbSet<Store.Domain.Reviews.ProductReviewReaction> ProductReviewReactions => Set<Store.Domain.Reviews.ProductReviewReaction>();
    public DbSet<Store.Domain.Shipping.MelhorEnvioCredential> MelhorEnvioCredentials => Set<Store.Domain.Shipping.MelhorEnvioCredential>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StoreDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
