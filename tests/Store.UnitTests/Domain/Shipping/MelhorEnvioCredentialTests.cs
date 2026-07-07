using Store.Domain.Exceptions;
using Store.Domain.Shipping;

namespace Store.UnitTests.Domain.Shipping;

/// <summary>Regras de expiração/refresh da credencial OAuth do Melhor Envio (ADR-054).</summary>
public class MelhorEnvioCredentialTests
{
    private static readonly DateTime Now = new(2026, 7, 2, 12, 0, 0, DateTimeKind.Utc);

    private static MelhorEnvioCredential Build(DateTime accessExp, DateTime refreshExp) =>
        new("acc-cipher", "ref-cipher", "Bearer", accessExp, refreshExp, "scope", sandbox: true, Now);

    [Fact]
    public void AccessTokenNeedsRefresh_WithinSkew_IsTrue()
    {
        var cred = Build(Now.AddHours(12), Now.AddDays(40));

        cred.AccessTokenNeedsRefresh(Now, TimeSpan.FromDays(2)).Should().BeTrue();
    }

    [Fact]
    public void AccessTokenNeedsRefresh_FarFromExpiry_IsFalse()
    {
        var cred = Build(Now.AddDays(20), Now.AddDays(40));

        cred.AccessTokenNeedsRefresh(Now, TimeSpan.FromDays(2)).Should().BeFalse();
    }

    [Fact]
    public void RefreshTokenExpired_AfterExpiry_IsTrue()
    {
        var cred = Build(Now.AddDays(-1), Now.AddMinutes(-1));

        cred.RefreshTokenExpired(Now).Should().BeTrue();
    }

    [Fact]
    public void UpdateTokens_RefreshesCiphersAndTimestamp()
    {
        var cred = Build(Now.AddDays(1), Now.AddDays(40));
        var later = Now.AddDays(1);

        cred.UpdateTokens("new-acc", "new-ref", "Bearer", later.AddDays(30), later.AddDays(45), later);

        cred.AccessTokenCipher.Should().Be("new-acc");
        cred.RefreshTokenCipher.Should().Be("new-ref");
        cred.LastRefreshedAt.Should().Be(later);
        cred.AccessTokenExpiresAt.Should().Be(later.AddDays(30));
    }

    [Fact]
    public void Ctor_EmptyCipher_Throws()
    {
        var act = () => new MelhorEnvioCredential("", "ref", "Bearer", Now, Now, "s", true, Now);

        act.Should().Throw<DomainException>();
    }
}
