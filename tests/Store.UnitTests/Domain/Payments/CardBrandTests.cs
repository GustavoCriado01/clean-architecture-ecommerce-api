using Store.Domain.Payments;

namespace Store.UnitTests.Domain.Payments;

public sealed class CardBrandTests
{
    [Theory]
    [InlineData("4111111111111111", CardBrand.Visa)]
    [InlineData("4012888888881881", CardBrand.Visa)]
    [InlineData("5555555555554444", CardBrand.Mastercard)]
    [InlineData("5105105105105100", CardBrand.Mastercard)]
    [InlineData("2223003122003222", CardBrand.Mastercard)] // new BIN range
    [InlineData("378282246310005", CardBrand.Amex)]
    [InlineData("371449635398431", CardBrand.Amex)]
    [InlineData("6362970000457013", CardBrand.Elo)]
    [InlineData("6370950000000005", CardBrand.Hiper)]
    public void Detect_Known_Brands(string pan, string expected)
    {
        CardBrand.Detect(pan).Should().Be(expected);
    }

    [Theory]
    [InlineData("1234567812345670")] // não conhecido
    [InlineData("")]
    [InlineData("  ")]
    public void Detect_Unknown_ReturnsFallback(string pan)
    {
        CardBrand.Detect(pan).Should().Be(CardBrand.Unknown);
    }

    [Theory]
    [InlineData("4111111111111111", true)]
    [InlineData("5555555555554444", true)]
    [InlineData("378282246310005", true)]
    [InlineData("4111111111111112", false)] // último dígito alterado
    [InlineData("0000000000000000", true)]  // valid pelo algoritmo (degenerate)
    [InlineData("123", false)]                // muito curto
    [InlineData("", false)]
    public void PassesLuhn_RespectsAlgorithm(string pan, bool expected)
    {
        CardBrand.PassesLuhn(pan).Should().Be(expected);
    }
}
