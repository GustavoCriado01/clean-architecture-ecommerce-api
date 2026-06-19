using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure.Email;

public sealed class FakeEmailProviderTests
{
    private static FakeEmailProvider Build() =>
        new(Options.Create(new EmailOptions { FromName = "Loja", FromEmail = "noreply@loja.com" }),
            NullLogger<FakeEmailProvider>.Instance);

    [Fact]
    public async Task SendAsync_ReturnsFakeSuccess_WithMessageId()
    {
        var provider = Build();

        var result = await provider.SendAsync(
            new EmailMessage("ana@example.com", "Assunto", "<p>oi</p>", "oi"),
            CancellationToken.None);

        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().NotBeNullOrEmpty();
        result.ProviderMessageId.Should().StartWith("fake-");
        result.IsTransient.Should().BeFalse();
    }

    [Fact]
    public void Name_IsFake()
    {
        Build().Name.Should().Be(EmailOptions.FakeProvider);
    }
}
