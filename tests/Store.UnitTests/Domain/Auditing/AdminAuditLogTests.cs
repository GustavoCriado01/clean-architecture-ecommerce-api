using Store.Domain.Admin;
using Store.Domain.Auditing;
using Store.Domain.Exceptions;

namespace Store.UnitTests.Domain.Auditing;

public sealed class AdminAuditLogTests
{
    private static AdminAuditLog New(string description = "fez algo") =>
        new(
            adminUserId: Guid.NewGuid(),
            adminUserNameSnapshot: "João Admin",
            adminUserEmailSnapshot: "joao@store.com",
            adminRoleSnapshot: AdminRole.Administrator,
            action: AdminAuditAction.ProductUpdated,
            entityType: AuditedEntityType.Product,
            entityId: "p1",
            entityDisplayNameSnapshot: "Camiseta Azul",
            description: description);

    [Fact]
    public void Ctor_PopulatesSnapshots()
    {
        var now = new DateTime(2026, 6, 7, 12, 0, 0, DateTimeKind.Utc);
        var log = new AdminAuditLog(
            Guid.NewGuid(), "Maria", "maria@store.com", AdminRole.Finance,
            AdminAuditAction.PaymentRefunded, AuditedEntityType.Payment, "ord-1", "#1234",
            "Maria reembolsou o pagamento do pedido #1234", now: now);

        log.AdminRoleSnapshot.Should().Be(AdminRole.Finance);
        log.Action.Should().Be(AdminAuditAction.PaymentRefunded);
        log.EntityType.Should().Be(AuditedEntityType.Payment);
        log.EntityDisplayNameSnapshot.Should().Be("#1234");
        log.CreatedAt.Should().Be(now);
    }

    [Fact]
    public void Ctor_EmptyAdminUserId_Throws()
    {
        var act = () => new AdminAuditLog(
            Guid.Empty, "x", "x@x.com", AdminRole.Administrator,
            AdminAuditAction.ProductCreated, AuditedEntityType.Product, "p1", "P", "desc");
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Ctor_EmptyDescription_Throws(string description)
    {
        var act = () => New(description);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Ctor_BlankName_FallsBackToUnknown()
    {
        var log = new AdminAuditLog(
            Guid.NewGuid(), "  ", "x@x.com", AdminRole.Support,
            AdminAuditAction.CouponCreated, AuditedEntityType.Coupon, "c1", "PROMO", "criou cupom");
        log.AdminUserNameSnapshot.Should().Be("(desconhecido)");
    }

    [Fact]
    public void Ctor_TruncatesOverlongContextFields()
    {
        var longUa = new string('a', 1000);
        var log = new AdminAuditLog(
            Guid.NewGuid(), "Maria", "maria@store.com", AdminRole.Administrator,
            AdminAuditAction.ProductUpdated, AuditedEntityType.Product, "p1", "P", "desc",
            userAgent: longUa);
        log.UserAgent!.Length.Should().Be(512);
    }

    [Fact]
    public void AdminAuditLog_HasNoMutators()
    {
        // Imutável: nenhuma propriedade pública com setter.
        var settable = typeof(AdminAuditLog).GetProperties()
            .Where(p => p.SetMethod is { IsPublic: true })
            .Select(p => p.Name)
            .ToArray();
        settable.Should().BeEmpty();
    }
}
