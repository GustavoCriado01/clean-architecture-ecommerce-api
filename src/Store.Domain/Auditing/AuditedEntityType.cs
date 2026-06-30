namespace Store.Domain.Auditing;

/// <summary>Tipo de recurso afetado por uma ação administrativa auditada.</summary>
public enum AuditedEntityType
{
    Product = 1,
    Category = 2,
    Order = 3,
    Payment = 4,
    Coupon = 5,
    AdminUser = 6,
    StoreSettings = 7,
    EmailTemplate = 8,
    Inventory = 9,
    OperationalIssue = 10,
    Shipment = 11,
    Customer = 12,
    OperationalAlert = 13,
    FinancialReconciliationRun = 14,
    FinancialReconciliationItem = 15,
    DataPrivacyRequest = 16,
    FeatureFlag = 17,
    Promotion = 18,
    SeoSetting = 19,
    ProductReview = 20
}
