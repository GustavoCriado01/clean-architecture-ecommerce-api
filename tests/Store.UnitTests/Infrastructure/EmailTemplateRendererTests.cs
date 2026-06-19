using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure;

public sealed class EmailTemplateRendererTests
{
    private readonly EmailTemplateRenderer _renderer = new();

    [Fact]
    public void Render_SubstitutesKnownPlaceholders()
    {
        var model = new Dictionary<string, string>
        {
            ["customerName"] = "Ana",
            ["orderNumber"] = "ORD-1",
        };

        var output = _renderer.Render("Olá, {customerName}! Pedido {orderNumber}.", model);
        output.Should().Be("Olá, Ana! Pedido ORD-1.");
    }

    [Fact]
    public void Render_LeavesUnknownPlaceholdersIntact()
    {
        var model = new Dictionary<string, string> { ["x"] = "yes" };
        _renderer.Render("Hi {missing}", model).Should().Be("Hi {missing}");
    }

    [Fact]
    public void Render_IsCaseInsensitiveOnKeys_WhenDictIs()
    {
        var model = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["OrderNumber"] = "ORD-X",
        };
        _renderer.Render("Pedido {orderNumber}", model).Should().Be("Pedido ORD-X");
    }

    [Fact]
    public void Render_EmptyModel_Returns_Template_Untouched()
    {
        var model = new Dictionary<string, string>();
        _renderer.Render("Sem placeholders {nada}", model).Should().Be("Sem placeholders {nada}");
    }
}
