using Store.Domain.Exceptions;
using Store.Domain.Seo;

namespace Store.UnitTests.Domain.Seo;

public sealed class SeoSettingTests
{
    private static readonly DateTime Now = new(2026, 6, 26, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void New_NormalizesPageKey()
    {
        var s = new SeoSetting("  HOME  ", Now);
        s.PageKey.Should().Be("home");
    }

    [Fact]
    public void New_InvalidPageKey_Throws()
    {
        var act = () => new SeoSetting("checkout", Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Update_TrimsAndStoresValues()
    {
        var s = new SeoSetting("home", Now);
        s.Update("  Loja X  ", "  Descrição  ", "https://x/og.jpg", Now);
        s.Title.Should().Be("Loja X");
        s.Description.Should().Be("Descrição");
        s.OgImageUrl.Should().Be("https://x/og.jpg");
    }

    [Fact]
    public void Update_EmptyBecomesNull()
    {
        var s = new SeoSetting("home", Now);
        s.Update("", "  ", null, Now);
        s.Title.Should().BeNull();
        s.Description.Should().BeNull();
        s.OgImageUrl.Should().BeNull();
    }

    [Theory]
    [InlineData("ftp://x")]
    [InlineData("/local/path")]
    public void Update_InvalidOgUrl_Throws(string url)
    {
        var s = new SeoSetting("home", Now);
        var act = () => s.Update(null, null, url, Now);
        act.Should().Throw<DomainException>();
    }
}
