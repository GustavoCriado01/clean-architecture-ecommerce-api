using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Notifications;
using Store.Domain.Settings;
using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure.Email;

public sealed class StoreBrandingProviderTests
{
    private static readonly DateTime Now = new(2026, 6, 2, 12, 0, 0, DateTimeKind.Utc);

    private static StoreBrandingProvider Build(StoreSettings? row, StoreBrandingOptions defaults)
    {
        var repo = Substitute.For<IStoreSettingsRepository>();
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns(row);
        return new StoreBrandingProvider(repo, Options.Create(defaults));
    }

    [Fact]
    public async Task ReturnsEnvironmentDefaults_WhenNoRow()
    {
        var defaults = new StoreBrandingOptions { StoreName = "Env Loja", PrimaryColor = "#111111" };
        var result = await Build(null, defaults).GetEffectiveAsync(CancellationToken.None);

        result.StoreName.Should().Be("Env Loja");
        result.PrimaryColor.Should().Be("#111111");
    }

    [Fact]
    public async Task DbValuesOverrideDefaults_FieldByField()
    {
        var defaults = new StoreBrandingOptions
        {
            StoreName = "Env Loja",
            PrimaryColor = "#111111",
            SupportEmail = "env@x.com",
        };
        var row = new StoreSettings(Now);
        row.Update("DB Loja", "#22aa55", null, null, null, "https://db.com", Now);

        var result = await Build(row, defaults).GetEffectiveAsync(CancellationToken.None);

        result.StoreName.Should().Be("DB Loja");       // override
        result.PrimaryColor.Should().Be("#22aa55");     // override
        result.WebsiteUrl.Should().Be("https://db.com"); // só no DB
        result.SupportEmail.Should().Be("env@x.com");   // herdado do ambiente (DB nulo)
    }
}
