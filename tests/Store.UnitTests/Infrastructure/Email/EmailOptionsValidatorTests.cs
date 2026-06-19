using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure.Email;

public sealed class EmailOptionsValidatorTests
{
    private readonly EmailOptionsValidator _validator = new();

    [Fact]
    public void Fake_WithoutApiKey_IsValid()
    {
        var result = _validator.Validate(null, new EmailOptions { Provider = "Fake" });
        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Resend_WithoutApiKey_Fails()
    {
        var options = new EmailOptions
        {
            Provider = "Resend",
            FromEmail = "noreply@loja.com",
            FromName = "Loja",
            Resend = new EmailResendOptions { ApiKey = null, BaseUrl = "https://api.resend.com" },
        };

        var result = _validator.Validate(null, options);

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("ApiKey");
    }

    [Fact]
    public void Resend_FullyConfigured_IsValid()
    {
        var options = new EmailOptions
        {
            Provider = "Resend",
            FromEmail = "noreply@loja.com",
            FromName = "Loja",
            Resend = new EmailResendOptions { ApiKey = "re_123", BaseUrl = "https://api.resend.com" },
        };

        _validator.Validate(null, options).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void OptionsPipeline_Resend_WithoutApiKey_ThrowsOnAccess()
    {
        // Mesma fiação do AddInfrastructure: Bind + validator + ValidateOnStart.
        // Acessar .Value dispara a validação — equivalente a falhar no startup.
        var services = new ServiceCollection();
        services.AddOptions<EmailOptions>()
            .Configure(o =>
            {
                o.Provider = "Resend";
                o.FromEmail = "noreply@loja.com";
                o.FromName = "Loja";
                o.Resend = new EmailResendOptions { ApiKey = null, BaseUrl = "https://api.resend.com" };
            })
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
        using var sp = services.BuildServiceProvider();

        var act = () => _ = sp.GetRequiredService<IOptions<EmailOptions>>().Value;

        act.Should().Throw<OptionsValidationException>().WithMessage("*ApiKey*");
    }
}
