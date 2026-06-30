using Store.Domain.Exceptions;
using Store.Domain.Settings;

namespace Store.UnitTests.Domain.Settings;

public sealed class StoreSettingsTests
{
    private static readonly DateTime Now = new(2026, 6, 2, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void New_UsesWellKnownSingletonId()
    {
        new StoreSettings(Now).Id.Should().Be(StoreSettings.WellKnownId);
    }

    [Fact]
    public void Update_StoresTrimmedValues_AndNormalizesUrl()
    {
        var s = new StoreSettings(Now);
        s.Update("  ACME  ", "#fff", "#0F172A", " ajuda@x.com ", " (11) 1 ", "https://x.com/", Now);

        s.StoreName.Should().Be("ACME");
        s.PrimaryColor.Should().Be("#fff");
        s.SecondaryColor.Should().Be("#0F172A");
        s.SupportEmail.Should().Be("ajuda@x.com");
        s.WebsiteUrl.Should().Be("https://x.com");   // trailing slash removido
    }

    [Fact]
    public void Update_EmptyStrings_BecomeNull()
    {
        var s = new StoreSettings(Now);
        s.Update("", null, "", " ", "", null, Now);

        s.StoreName.Should().BeNull();
        s.PrimaryColor.Should().BeNull();
        s.WebsiteUrl.Should().BeNull();
    }

    [Fact]
    public void Update_DoesNotTouchLogoOrHero()
    {
        var s = new StoreSettings(Now);
        s.SetLogo("https://cdn.x/store-assets/logo.webp?v=1", "store-assets/logo.webp", Now);
        s.SetHomeHero("https://cdn.x/store-assets/home-hero.webp?v=1", "store-assets/home-hero.webp", Now);

        s.Update("ACME", null, null, null, null, null, Now);

        s.LogoUrl.Should().Be("https://cdn.x/store-assets/logo.webp?v=1");
        s.HomeHeroImageUrl.Should().Be("https://cdn.x/store-assets/home-hero.webp?v=1");
    }

    [Fact]
    public void SetLogo_And_ClearLogo()
    {
        var s = new StoreSettings(Now);
        s.SetLogo("https://cdn.x/store-assets/logo.webp?v=9", "store-assets/logo.webp", Now);
        s.LogoUrl.Should().Be("https://cdn.x/store-assets/logo.webp?v=9");
        s.LogoStorageKey.Should().Be("store-assets/logo.webp");

        s.ClearLogo(Now);
        s.LogoUrl.Should().BeNull();
        s.LogoStorageKey.Should().BeNull();
    }

    [Fact]
    public void SetHomeHero_And_ClearHomeHero()
    {
        var s = new StoreSettings(Now);
        s.SetHomeHero("https://cdn.x/store-assets/home-hero.webp?v=9", "store-assets/home-hero.webp", Now);
        s.HomeHeroImageUrl.Should().Be("https://cdn.x/store-assets/home-hero.webp?v=9");
        s.HomeHeroStorageKey.Should().Be("store-assets/home-hero.webp");

        s.ClearHomeHero(Now);
        s.HomeHeroImageUrl.Should().BeNull();
        s.HomeHeroStorageKey.Should().BeNull();
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#12")]
    [InlineData("#1234")]
    [InlineData("rgb(0,0,0)")]
    public void Update_InvalidColor_Throws(string color)
    {
        var s = new StoreSettings(Now);
        var act = () => s.Update(null, color, null, null, null, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("ftp://x.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("x.com")]
    public void Update_InvalidWebsiteUrl_Throws(string url)
    {
        var s = new StoreSettings(Now);
        var act = () => s.Update(null, null, null, null, null, url, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void New_HasSensibleStorefrontDefaults()
    {
        var s = new StoreSettings(Now);
        s.AnnouncementEnabled.Should().BeTrue();
        s.AnnouncementText.Should().BeNull();
        s.MaxInterestFreeInstallments.Should().Be(10);
        s.ShowPixPrice.Should().BeTrue();
        s.PixDiscountPercent.Should().Be(5);
    }

    [Fact]
    public void ConfigureStorefront_StoresValues_AndTrimsAnnouncement()
    {
        var s = new StoreSettings(Now);
        s.ConfigureStorefront(false, "  Frete grátis  ", 6, false, 8, Now);

        s.AnnouncementEnabled.Should().BeFalse();
        s.AnnouncementText.Should().Be("Frete grátis");
        s.MaxInterestFreeInstallments.Should().Be(6);
        s.ShowPixPrice.Should().BeFalse();
        s.PixDiscountPercent.Should().Be(8);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void ConfigureStorefront_InvalidInstallments_Throws(int parcels)
    {
        var s = new StoreSettings(Now);
        var act = () => s.ConfigureStorefront(true, null, parcels, true, 5, Now);
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void ConfigureStorefront_InvalidPixDiscount_Throws(int pct)
    {
        var s = new StoreSettings(Now);
        var act = () => s.ConfigureStorefront(true, null, 10, true, pct, Now);
        act.Should().Throw<DomainException>();
    }
}
