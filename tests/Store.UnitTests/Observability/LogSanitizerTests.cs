using Store.Infrastructure.Observability;

namespace Store.UnitTests.Observability;

/// <summary>ADR-049: sanitização para logs (sem PII/segredo).</summary>
public class LogSanitizerTests
{
    [Theory]
    [InlineData("maria@dominio.com", "m***@dominio.com")]
    [InlineData("a@b.com", "a***@b.com")]
    public void MaskEmail_MascaraLocalPart(string input, string expected)
    {
        LogSanitizer.MaskEmail(input).Should().Be(expected);
    }

    [Fact]
    public void MaskEmail_NullOrEmpty_Passthrough()
    {
        LogSanitizer.MaskEmail(null).Should().BeNull();
        LogSanitizer.MaskEmail("").Should().Be("");
    }

    [Fact]
    public void MaskDocument_MantemSoDoisUltimosDigitos()
    {
        LogSanitizer.MaskDocument("123.456.789-09").Should().Be("***09");
    }

    [Fact]
    public void SanitizeException_RemoveQuebrasELimita()
    {
        var ex = new InvalidOperationException("linha1\nlinha2  com   espaços");
        var result = LogSanitizer.SanitizeException(ex);
        result.Should().NotContain("\n");
        result.Should().Be("linha1 linha2 com espaços");
    }

    [Fact]
    public void SanitizeException_Trunca()
    {
        var ex = new Exception(new string('x', 500));
        LogSanitizer.SanitizeException(ex, maxLength: 50).Should().HaveLength(51); // 50 + "…"
    }
}
