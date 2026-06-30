using Store.Domain.Exceptions;
using Store.Domain.Newsletter;

namespace Store.UnitTests.Domain.Newsletter;

public sealed class NewsletterSubscriberTests
{
    private static readonly DateTime Now = new(2026, 6, 26, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void New_NormalizesEmailAndCode()
    {
        var s = new NewsletterSubscriber("  Cliente@Exemplo.COM ", "storefront", " bemvindoab12 ", Now);
        s.Email.Should().Be("cliente@exemplo.com");
        s.WelcomeCouponCode.Should().Be("BEMVINDOAB12");
        s.Source.Should().Be("storefront");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("semarroba")]
    public void New_InvalidEmail_Throws(string email)
    {
        var act = () => new NewsletterSubscriber(email, null, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void New_AllowsNullCouponAndSource()
    {
        var s = new NewsletterSubscriber("a@b.com", null, null, Now);
        s.WelcomeCouponCode.Should().BeNull();
        s.Source.Should().BeNull();
    }
}
