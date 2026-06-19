using Store.Domain.Admin;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.Admin;

public class AdminUserLockoutTests
{
    private static readonly DateTime Now = new(2026, 6, 9, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);

    private static AdminUser NewAdmin() =>
        new("Admin Teste", new Email("admin@example.com"), AdminRole.Administrator, Now);

    [Fact]
    public void RegisterFailedLogin_BelowThreshold_DoesNotLock()
    {
        var admin = NewAdmin();

        var locked = admin.RegisterFailedLogin(Now, maxAttempts: 5, Window, Lockout);

        locked.Should().BeFalse();
        admin.FailedLoginAttempts.Should().Be(1);
        admin.IsLockedOut(Now).Should().BeFalse();
    }

    [Fact]
    public void RegisterFailedLogin_ReachingThreshold_LocksAndResetsCounter()
    {
        var admin = NewAdmin();

        bool locked = false;
        var lockMoment = Now;
        for (var i = 0; i < 5; i++)
        {
            lockMoment = Now.AddSeconds(i);
            locked = admin.RegisterFailedLogin(lockMoment, maxAttempts: 5, Window, Lockout);
        }

        locked.Should().BeTrue();
        admin.IsLockedOut(lockMoment.AddMinutes(5)).Should().BeTrue();
        // O bloqueio é contado a partir do momento do lock (último fail).
        admin.IsLockedOut(lockMoment.Add(Lockout).AddSeconds(1)).Should().BeFalse();
        admin.FailedLoginAttempts.Should().Be(0); // reiniciado após bloquear
    }

    [Fact]
    public void RegisterFailedLogin_OutsideWindow_RestartsCount()
    {
        var admin = NewAdmin();

        admin.RegisterFailedLogin(Now, maxAttempts: 5, Window, Lockout);
        // Falha muito depois: janela expira, contador reinicia em 1.
        admin.RegisterFailedLogin(Now.Add(Window).AddMinutes(1), maxAttempts: 5, Window, Lockout);

        admin.FailedLoginAttempts.Should().Be(1);
    }

    [Fact]
    public void RegisterLogin_ResetsLockoutState()
    {
        var admin = NewAdmin();
        admin.RegisterFailedLogin(Now, maxAttempts: 1, Window, Lockout); // bloqueia
        admin.IsLockedOut(Now).Should().BeTrue();

        admin.RegisterLogin(Now.AddMinutes(20));

        admin.IsLockedOut(Now.AddMinutes(20)).Should().BeFalse();
        admin.FailedLoginAttempts.Should().Be(0);
        admin.LockoutUntil.Should().BeNull();
        admin.LastLoginAt.Should().Be(Now.AddMinutes(20));
    }
}
