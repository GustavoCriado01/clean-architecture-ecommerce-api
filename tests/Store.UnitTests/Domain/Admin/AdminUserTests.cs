using Store.Domain.Admin;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.Admin;

public sealed class AdminUserTests
{
    private static AdminUser New(
        string name = "Maria Admin",
        string email = "maria@store.com",
        AdminRole role = AdminRole.Administrator) =>
        new(name, new Email(email), role);

    [Fact]
    public void Ctor_CreatesActiveAdmin_WithoutPassword()
    {
        var now = new DateTime(2026, 6, 7, 12, 0, 0, DateTimeKind.Utc);

        var admin = new AdminUser("Maria Admin", new Email("maria@store.com"), AdminRole.Support, now);

        admin.Name.Should().Be("Maria Admin");
        admin.Email.Value.Should().Be("maria@store.com");
        admin.Role.Should().Be(AdminRole.Support);
        admin.IsActive.Should().BeTrue();
        admin.CreatedAt.Should().Be(now);
        admin.LastLoginAt.Should().BeNull();
        admin.HasPassword.Should().BeFalse();
        admin.MustChangePassword.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("ab")]
    public void Ctor_InvalidName_Throws(string name)
    {
        var act = () => new AdminUser(name, new Email("a@b.com"), AdminRole.Administrator);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Ctor_TrimsName()
    {
        var admin = New(name: "  João  ");
        admin.Name.Should().Be("João");
    }

    [Fact]
    public void Ctor_UndefinedRole_Throws()
    {
        var act = () => new AdminUser("Maria Admin", new Email("a@b.com"), (AdminRole)99);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void ChangeRole_UpdatesRole()
    {
        var admin = New(role: AdminRole.Support);
        admin.ChangeRole(AdminRole.Finance);
        admin.Role.Should().Be(AdminRole.Finance);
    }

    [Fact]
    public void ChangeRole_Undefined_Throws()
    {
        var admin = New();
        var act = () => admin.ChangeRole((AdminRole)0);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Deactivate_And_Activate_ToggleStatus()
    {
        var admin = New();

        admin.Deactivate();
        admin.IsActive.Should().BeFalse();

        admin.Activate();
        admin.IsActive.Should().BeTrue();
    }

    [Fact]
    public void RegisterLogin_SetsLastLoginAt()
    {
        var admin = New();
        var now = new DateTime(2026, 6, 7, 9, 30, 0, DateTimeKind.Utc);

        admin.RegisterLogin(now);

        admin.LastLoginAt.Should().Be(now);
    }

    [Fact]
    public void SetTemporaryPassword_StoresHash_AndRequiresChange()
    {
        var admin = New();

        admin.SetTemporaryPassword("hashed-temp");

        admin.PasswordHash.Should().Be("hashed-temp");
        admin.HasPassword.Should().BeTrue();
        admin.MustChangePassword.Should().BeTrue();
    }

    [Fact]
    public void ChangePassword_StoresHash_AndClearsRequirement()
    {
        var admin = New();
        admin.SetTemporaryPassword("hashed-temp");

        admin.ChangePassword("hashed-new");

        admin.PasswordHash.Should().Be("hashed-new");
        admin.MustChangePassword.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void SetTemporaryPassword_EmptyHash_Throws(string hash)
    {
        var admin = New();
        var act = () => admin.SetTemporaryPassword(hash);
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ChangePassword_EmptyHash_Throws(string hash)
    {
        var admin = New();
        var act = () => admin.ChangePassword(hash);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Rename_ChangesName()
    {
        var admin = New();
        admin.Rename("Novo Nome");
        admin.Name.Should().Be("Novo Nome");
    }

    [Fact]
    public void ChangeEmail_UpdatesEmail()
    {
        var admin = New();
        admin.ChangeEmail(new Email("novo@store.com"));
        admin.Email.Value.Should().Be("novo@store.com");
    }

    // ---- 2FA --------------------------------------------------------------

    [Fact]
    public void StartTwoFactorSetup_StoresPendingSecret_WithoutEnabling()
    {
        var admin = New();
        admin.StartTwoFactorSetup("SECRET123");
        admin.TwoFactorSecret.Should().Be("SECRET123");
        admin.TwoFactorEnabled.Should().BeFalse();
    }

    [Fact]
    public void StartTwoFactorSetup_WhenAlreadyEnabled_Throws()
    {
        var admin = New();
        admin.StartTwoFactorSetup("SECRET123");
        admin.EnableTwoFactor(new[] { new AdminTwoFactorBackupCode(admin.Id, "h", DateTime.UtcNow) });

        var act = () => admin.StartTwoFactorSetup("OUTRO");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void EnableTwoFactor_WithoutSecret_Throws()
    {
        var admin = New();
        var act = () => admin.EnableTwoFactor(Array.Empty<AdminTwoFactorBackupCode>());
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Enable_Then_Disable_ClearsSecretAndCodes()
    {
        var admin = New();
        admin.StartTwoFactorSetup("SECRET123");
        admin.EnableTwoFactor(new[] { new AdminTwoFactorBackupCode(admin.Id, "h", DateTime.UtcNow) });
        admin.TwoFactorEnabled.Should().BeTrue();
        admin.BackupCodes.Should().HaveCount(1);

        admin.DisableTwoFactor();
        admin.TwoFactorEnabled.Should().BeFalse();
        admin.TwoFactorSecret.Should().BeNull();
        admin.BackupCodes.Should().BeEmpty();
    }

    [Fact]
    public void ConsumeBackupCode_MarksUsed_AndRejectsReuse()
    {
        var admin = New();
        var now = DateTime.UtcNow;
        var code = new AdminTwoFactorBackupCode(admin.Id, "h", now);
        admin.StartTwoFactorSetup("SECRET123");
        admin.EnableTwoFactor(new[] { code });

        admin.ConsumeBackupCode(code, now);
        code.IsUsed.Should().BeTrue();

        var act = () => admin.ConsumeBackupCode(code, now);
        act.Should().Throw<DomainException>();
    }
}
