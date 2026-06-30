namespace Store.Domain.Auditing;

/// <summary>
/// Ações administrativas auditáveis. Distinto de <see cref="Store.Domain.Inventory.MovementType"/>
/// (livro-razão de estoque): aqui o foco é a AÇÃO DE NEGÓCIO de um usuário admin.
/// O enum cobre categorias futuras; a v1 emite apenas as ações que já existem.
/// </summary>
public enum AdminAuditAction
{
    ProductCreated = 1,
    ProductUpdated = 2,
    ProductPriceChanged = 3,
    ProductActivated = 4,
    ProductDeactivated = 5,
    ProductStockAdjusted = 6,
    // Delete lógico (ADR-038).
    ProductSoftDeleted = 7,
    ProductRestored = 8,

    CategoryCreated = 10,
    CategoryUpdated = 11,
    CategoryActivated = 12,
    CategoryDeactivated = 13,
    CategorySoftDeleted = 14,
    CategoryRestored = 15,

    OrderCancelled = 20,
    OrderStatusChanged = 21,
    TrackingUpdated = 22,

    PaymentRefunded = 30,
    PaymentStatusChanged = 31,

    CouponCreated = 40,
    CouponUpdated = 41,
    CouponActivated = 42,
    CouponDeactivated = 43,
    CouponSoftDeleted = 44,
    CouponRestored = 45,

    // Cliente (ADR-038). Delete lógico ≠ anonimização LGPD.
    CustomerSoftDeleted = 46,
    CustomerRestored = 47,

    AdminUserCreated = 50,
    AdminUserUpdated = 51,
    AdminUserRoleChanged = 52,
    AdminUserActivated = 53,
    AdminUserDeactivated = 54,
    AdminUserPasswordReset = 55,
    AdminTwoFactorEnabled = 56,
    AdminTwoFactorDisabled = 57,

    VisualIdentityUpdated = 60,
    EmailTemplateUpdated = 61,
    SettingsUpdated = 62,

    // Resiliência operacional (ADR-034).
    OperationalIssueResolved = 70,
    OperationalIssueIgnored = 71,
    OperationalIssueRetried = 72,

    // Central de Alertas Operacionais (ADR-041).
    OperationalAlertAcknowledged = 80,
    OperationalAlertResolved = 81,
    OperationalAlertIgnored = 82,

    // Reconciliação Financeira / Fechamento (ADR-042).
    FinancialReconciliationExecuted = 90,
    FinancialReconciliationItemReviewed = 91,
    FinancialReconciliationItemIgnored = 92,
    FinancialReconciliationItemResolved = 93,

    // LGPD / Privacidade (ADR-045).
    DataPrivacyRequestApproved = 100,
    DataPrivacyRequestRejected = 101,
    CustomerAnonymized = 102,

    // Feature Flags / Kill Switch (ADR-046).
    FeatureFlagChanged = 110,

    // Exportação de dados (ADR-047).
    DataExported = 120,

    // Promoções / conteúdo da vitrine (ADR-050).
    PromotionCreated = 130,
    PromotionUpdated = 131,
    PromotionDeleted = 132,
    FeaturedProductsUpdated = 133,

    // Avaliações de produto (ADR-053).
    ReviewReplied = 140,
    ReviewModerated = 141,
    ReviewDeleted = 142
}
