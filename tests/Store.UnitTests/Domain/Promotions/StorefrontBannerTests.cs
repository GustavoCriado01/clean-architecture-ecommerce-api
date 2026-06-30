using Store.Domain.Exceptions;
using Store.Domain.Promotions;

namespace Store.UnitTests.Domain.Promotions;

public sealed class StorefrontBannerTests
{
    private static readonly DateTime Now = new(2026, 6, 26, 12, 0, 0, DateTimeKind.Utc);

    private static StorefrontBanner Hero(string title = "Promo")
        => new(BannerPlacement.Hero, title, null, null, null, 0, true, null, null, null, Now);

    [Fact]
    public void New_TrimsTitle_AndStartsWithoutImage()
    {
        var b = new StorefrontBanner(BannerPlacement.Hero, "  Liquida  ", null, null, null, 0, true, null, null, null, Now);
        b.Title.Should().Be("Liquida");
        b.ImageUrl.Should().BeNull();
        b.Placement.Should().Be(BannerPlacement.Hero);
    }

    [Fact]
    public void New_EmptyTitle_Throws()
    {
        var act = () => new StorefrontBanner(BannerPlacement.Hero, "  ", null, null, null, 0, true, null, null, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("ftp://x")]
    [InlineData("mailto:a@b")]
    public void Update_InvalidCtaLink_Throws(string url)
    {
        var b = Hero();
        var act = () => b.Update("t", null, "Comprar", url, 0, true, null, null, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("/products")]
    [InlineData("https://loja.com/x")]
    public void Update_AcceptsInternalAndHttpLinks(string url)
    {
        var b = Hero();
        b.Update("t", null, "Comprar", url, 0, true, null, null, null, Now);
        b.CtaUrl.Should().Be(url);
    }

    [Fact]
    public void Update_StartAfterEnd_Throws()
    {
        var b = Hero();
        var act = () => b.Update("t", null, null, null, 0, true, Now.AddDays(2), Now, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Modal_NormalizesDelay_Default_WhenNull()
    {
        var b = new StorefrontBanner(BannerPlacement.Modal, "M", null, null, null, 0, true, null, null, null, Now);
        b.ModalDelaySeconds.Should().Be(StorefrontBanner.DefaultModalDelaySeconds);
    }

    [Fact]
    public void NonModal_IgnoresDelay()
    {
        var b = new StorefrontBanner(BannerPlacement.Hero, "H", null, null, null, 0, true, null, null, 99, Now);
        b.ModalDelaySeconds.Should().BeNull();
    }

    [Fact]
    public void IsActiveAt_RespectsWindowAndEnabled()
    {
        var b = new StorefrontBanner(BannerPlacement.Hero, "H", null, null, null, 0, true,
            Now.AddDays(-1), Now.AddDays(1), null, Now);
        b.IsActiveAt(Now).Should().BeTrue();
        b.IsActiveAt(Now.AddDays(-2)).Should().BeFalse();
        b.IsActiveAt(Now.AddDays(2)).Should().BeFalse();

        b.Update("H", null, null, null, 0, false, null, null, null, Now);
        b.IsActiveAt(Now).Should().BeFalse();
    }

    [Fact]
    public void SetImage_And_ClearImage()
    {
        var b = Hero();
        b.SetImage("https://cdn/x.webp?v=1", "promotions/x.webp", Now);
        b.ImageUrl.Should().Be("https://cdn/x.webp?v=1");
        b.ImageStorageKey.Should().Be("promotions/x.webp");

        b.ClearImage(Now);
        b.ImageUrl.Should().BeNull();
        b.ImageStorageKey.Should().BeNull();
    }
}
