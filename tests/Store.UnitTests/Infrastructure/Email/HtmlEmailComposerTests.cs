using Store.Application.Abstractions.Services;
using Store.Application.Notifications;
using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure.Email;

public sealed class HtmlEmailComposerTests
{
    private static readonly DateTime Now = new(2026, 6, 2, 12, 0, 0, DateTimeKind.Utc);

    private static HtmlEmailComposer NewComposer()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(Now);
        return new HtmlEmailComposer(clock);
    }

    private static string Compose(string content, Dictionary<string, string> model, string title, StoreBrandingOptions? branding = null)
        => NewComposer().Compose(content, model, title, branding ?? new StoreBrandingOptions());

    private static Dictionary<string, string> Model(params (string Key, string Value)[] pairs)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in pairs) d[k] = v;
        return d;
    }

    [Fact]
    public void Compose_WrapsContent_InMasterLayout()
    {
        var html = Compose("<p>conteúdo</p>", Model(), "Assunto X");

        html.Should().StartWith("<!DOCTYPE html>");
        html.Should().Contain("<p>conteúdo</p>");
        html.Should().Contain("max-width:600px");
        html.Should().Contain("Não responda esta mensagem.");
        html.Should().Contain("<title>Assunto X</title>");
    }

    [Fact]
    public void Compose_AppliesBrandingFallbacks_WhenEmpty()
    {
        var html = Compose("<p>x</p>", Model(), "t");

        html.Should().Contain("Sua Loja");          // StoreName default
        html.Should().Contain("#2563eb");            // PrimaryColor default
        html.Should().Contain($"&copy; {Now.Year}");
    }

    [Fact]
    public void Compose_UsesCustomBranding()
    {
        var branding = new StoreBrandingOptions
        {
            StoreName = "Loja Premium",
            PrimaryColor = "#ff0000",
            WebsiteUrl = "https://loja.exemplo.com/",
        };
        var html = Compose("<p>x</p>", Model(), "t", branding);

        html.Should().Contain("Loja Premium");
        html.Should().Contain("#ff0000");
        html.Should().Contain("https://loja.exemplo.com"); // trailing slash normalizado
    }

    [Fact]
    public void Compose_InvalidColor_FallsBackToDefault()
    {
        var branding = new StoreBrandingOptions { PrimaryColor = "red; background:url(evil)" };
        var html = Compose("<p>x</p>", Model(), "t", branding);

        html.Should().NotContain("evil");
        html.Should().Contain("#2563eb");
    }

    [Fact]
    public void Compose_EscapesPlaceholders_PreventingXss()
    {
        var html = Compose("<p>{customerName}</p>", Model(("customerName", "<script>alert(1)</script>")), "t");

        html.Should().NotContain("<script>alert(1)</script>");
        html.Should().Contain("&lt;script&gt;");
    }

    [Fact]
    public void Compose_HtmlSuffixKeys_AreInjectedRaw()
    {
        var html = Compose("{itemsHtml}", Model(("itemsHtml", "<table id=\"rep\"></table>")), "t");

        html.Should().Contain("<table id=\"rep\"></table>");
    }

    [Fact]
    public void Compose_UnknownPlaceholder_IsRemoved_NotLeaked()
    {
        var html = Compose("<p>{naoExiste}</p>", Model(), "t");

        html.Should().Contain("<p></p>");
        html.Should().NotContain("{naoExiste}");
    }

    [Fact]
    public void Compose_ConditionalIf_ShowsBlock_WhenKeyPresent()
    {
        var html = Compose("{{#if reason}}Motivo: {reason}{{/if}}", Model(("reason", "Sem estoque")), "t");
        html.Should().Contain("Motivo: Sem estoque");
    }

    [Fact]
    public void Compose_ConditionalIf_HidesBlock_WhenKeyAbsent()
    {
        var html = Compose("<p>antes</p>{{#if reason}}NÃO MOSTRAR{{/if}}<p>depois</p>", Model(), "t");
        html.Should().NotContain("NÃO MOSTRAR");
        html.Should().Contain("<p>antes</p>");
        html.Should().Contain("<p>depois</p>");
    }

    [Fact]
    public void Compose_Logo_ShownWhenConfigured_ElseStoreName()
    {
        var withLogo = new StoreBrandingOptions { LogoUrl = "https://cdn.exemplo.com/logo.png", StoreName = "ACME" };
        Compose("<p>x</p>", Model(), "t", withLogo)
            .Should().Contain("src=\"https://cdn.exemplo.com/logo.png\"");

        // Sem logo: header cai para o nome textual da loja.
        var noLogo = new StoreBrandingOptions { StoreName = "ACME" };
        var html = Compose("<p>x</p>", Model(), "t", noLogo);
        html.Should().NotContain("<img src=\"https://cdn");
        html.Should().Contain("ACME");
    }

    [Fact]
    public void Compose_DoesNotLeak_UnknownSlots_OrConditionalSyntax()
    {
        var html = Compose("<p>{{slotDesconhecido}}</p>", Model(), "t");
        html.Should().Contain("<p></p>");
        html.Should().NotContain("{{");
        html.Should().NotContain("{{#if");
    }

    [Fact]
    public void ComposeText_AddsBrandHeaderAndFooter()
    {
        var text = NewComposer().ComposeText("Corpo do e-mail.", new StoreBrandingOptions { StoreName = "ACME" });
        text.Should().Contain("ACME");
        text.Should().Contain("Corpo do e-mail.");
        text.Should().Contain("Não responda esta mensagem.");
    }

    [Theory]
    [MemberData(nameof(SeedTemplates))]
    public void Compose_CriticalTemplates_RenderWithoutLeftoverTokens(string key, string html)
    {
        var model = Model(
            ("customerName", "Maria & Cia"),
            ("orderNumber", "ORD-99"),
            ("date", "02/06/2026"),
            ("itemCount", "3"),
            ("subtotal", "180.00"),
            ("shipping", "19.90"),
            ("discount", "0.00"),
            ("total", "199.90"),
            ("trackingCode", "BR123"),
            ("reason", "Sem estoque"),
            ("code", "145314"),
            ("threshold", "5"),
            ("restocked", "3"),
            ("itemsHtml", "<table><tr><td>Camiseta</td></tr></table>"),
            ("itemsText", "- Camiseta x1"),
            ("addressHtml", "<div>Rua X, 10</div>"),
            ("addressText", "Rua X, 10"),
            ("bodyHtml", "<div>resumo</div>"));

        var output = Compose(html, model, key);

        output.Should().StartWith("<!DOCTYPE html>");
        output.Should().NotContain("{{#if");
        output.Should().NotContain("{{content}}");
        output.Should().NotContain("{customerName}");
        output.Should().NotContain("{orderNumber}");
        output.Should().NotContain("{itemsHtml}");
        output.Should().NotContain("{addressHtml}");
        output.Should().NotContain("{subtotal}");
        output.Should().NotContain("{code}");
        // Nome com caractere especial deve sair escapado (anti-XSS).
        if (html.Contains("{customerName}"))
            output.Should().Contain("Maria &amp; Cia");
    }

    public static IEnumerable<object[]> SeedTemplates() =>
        EmailTemplateSeed.All.Select(t => new object[] { t.Key, t.HtmlBody });

    // ---- Hotfix: botão/link no e-mail de confirmação ------------------------

    private static string ConfirmationHtml =>
        EmailTemplateSeed.All.Single(t => t.Key == "customer.account.email_confirmation").HtmlBody;

    private static Dictionary<string, string> ConfirmationModel() =>
        Model(("customerName", "Ana"), ("customerEmail", "ana@example.com"), ("code", "145314"));

    [Fact]
    public void ConfirmationTemplate_WithWebsiteUrl_RendersAbsoluteVerifyLink_AndCode()
    {
        var branding = new StoreBrandingOptions { WebsiteUrl = "https://loja.exemplo.com" };
        var html = Compose(ConfirmationHtml, ConfirmationModel(), "Confirme seu e-mail", branding);

        html.Should().Contain("Confirmar meu e-mail"); // botão presente
        html.Should().Contain("https://loja.exemplo.com/verify-email?email=ana@example.com");
        html.Should().Contain("145314"); // código continua visível
        html.Should().NotContain("{{websiteUrl}}");
    }

    [Fact]
    public void ConfirmationTemplate_WithoutWebsiteUrl_FallsBackToRelativeVerifyLink()
    {
        // Sem WebsiteUrl o slot resolve vazio: sobra a URL relativa, e o botão
        // continua presente (fallback documentado — não quebra).
        var html = Compose(ConfirmationHtml, ConfirmationModel(), "Confirme seu e-mail");

        html.Should().Contain("Confirmar meu e-mail");
        html.Should().Contain("href=\"/verify-email?email=ana@example.com\"");
        html.Should().Contain("145314");
        html.Should().NotContain("{{websiteUrl}}");
    }
}
