using Store.Domain.Exceptions;
using static Store.UnitTests.Domain.TestFactories;

namespace Store.UnitTests.Domain.Customers;

public class CustomerTests
{
    [Fact]
    public void Constructor_Valid_BuildsCustomer()
    {
        var c = SampleCustomer();
        c.Name.Should().Be("Ana Silva");
        c.Email.Value.Should().Be("ana@example.com");
        c.Addresses.Should().BeEmpty();
    }

    [Fact]
    public void AddAddress_AsPrimary_StoresAndMarks()
    {
        var c = SampleCustomer();
        var id = c.AddAddress(SampleAddress(), isPrimary: true);
        c.Addresses.Should().ContainSingle(a => a.Id == id && a.IsPrimary);
    }

    [Fact]
    public void AddAddress_SecondPrimary_DemotesPrevious()
    {
        var c = SampleCustomer();
        var first = c.AddAddress(SampleAddress(), isPrimary: true);
        var second = c.AddAddress(SampleAddress(), isPrimary: true);

        c.Addresses.Single(a => a.Id == first).IsPrimary.Should().BeFalse();
        c.Addresses.Single(a => a.Id == second).IsPrimary.Should().BeTrue();
        c.Addresses.Count(a => a.IsPrimary).Should().Be(1);
    }

    [Fact]
    public void MarkAddressAsPrimary_DemotesOthers()
    {
        var c = SampleCustomer();
        var first = c.AddAddress(SampleAddress(), isPrimary: true);
        var second = c.AddAddress(SampleAddress(), isPrimary: false);

        c.MarkAddressAsPrimary(second);

        c.Addresses.Single(a => a.Id == first).IsPrimary.Should().BeFalse();
        c.Addresses.Single(a => a.Id == second).IsPrimary.Should().BeTrue();
    }

    [Fact]
    public void RemoveAddress_Primary_AutoPromotesAnother()
    {
        // HOTFIX (D.5) — ao remover o principal, promove outro automaticamente
        // para o cliente não ficar sem endereço principal.
        var c = SampleCustomer();
        var first = c.AddAddress(SampleAddress(), isPrimary: true);
        var second = c.AddAddress(SampleAddress(), isPrimary: false);

        c.RemoveAddress(first);

        c.Addresses.Should().ContainSingle().Which.Id.Should().Be(second);
        c.Addresses.Count(a => a.IsPrimary).Should().Be(1);
    }

    [Fact]
    public void RemoveAddress_NotFound_Throws()
    {
        var c = SampleCustomer();
        var act = () => c.RemoveAddress(Guid.NewGuid());
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void AtMostOnePrimary_IsAlwaysHeld()
    {
        var c = SampleCustomer();
        c.AddAddress(SampleAddress(), isPrimary: true);
        c.AddAddress(SampleAddress(), isPrimary: true);
        c.AddAddress(SampleAddress(), isPrimary: false);

        c.Addresses.Count(a => a.IsPrimary).Should().Be(1);
    }

    // ---- Phone (Fase 14) -------------------------------------------------

    [Fact]
    public void Constructor_WithoutPhone_SetsNull()
    {
        // Débito técnico: telefone é opcional. Ausência (vazio) é aceita e normalizada para null.
        var empty = new global::Store.Domain.Customers.Customer(
            "Ana", new global::Store.Domain.ValueObjects.Email("ana@example.com"), "");
        empty.Phone.Should().BeNull();

        // Omitir o parâmetro (default null) também é válido.
        var omitted = new global::Store.Domain.Customers.Customer(
            "Ana", new global::Store.Domain.ValueObjects.Email("ana@example.com"));
        omitted.Phone.Should().BeNull();
    }

    [Fact]
    public void Constructor_InvalidPhone_Throws()
    {
        Action act = () => new global::Store.Domain.Customers.Customer(
            "Ana", new global::Store.Domain.ValueObjects.Email("ana@example.com"), "123");
        act.Should().Throw<DomainException>().WithMessage("*Telefone*");
    }

    [Fact]
    public void Constructor_MaskedPhone_NormalizesToDigits()
    {
        var c = new global::Store.Domain.Customers.Customer(
            "Ana", new global::Store.Domain.ValueObjects.Email("ana@example.com"), "(11) 99999-9999");
        c.Phone.Should().Be("11999999999");
    }

    [Fact]
    public void Constructor_Landline10Digits_Throws()
    {
        // Hotfix telefone: a loja aceita apenas celular (11 dígitos). Fixo é rejeitado.
        Action act = () => new global::Store.Domain.Customers.Customer(
            "Ana", new global::Store.Domain.ValueObjects.Email("ana@example.com"), "1133334444");
        act.Should().Throw<DomainException>().WithMessage("*celular*");
    }

    [Fact]
    public void Constructor_InternationalPrefix_Throws()
    {
        // DDI (+55) deixou de ser aceito — o backend persiste só os 11 dígitos do celular.
        Action act = () => new global::Store.Domain.Customers.Customer(
            "Ana", new global::Store.Domain.ValueObjects.Email("ana@example.com"), "+5511999999999");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void SetPhone_ValidMobile_NormalizesToDigits()
    {
        var c = SampleCustomer();
        c.SetPhone("(21) 98888-7777");
        c.Phone.Should().Be("21988887777");
    }

    [Fact]
    public void SetPhone_Invalid_Throws()
    {
        var c = SampleCustomer();
        Action act = () => c.SetPhone("abc");
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SetPhone_EmptyOrNull_ClearsToNull(string? input)
    {
        // Telefone opcional: ausência limpa o valor para null, sem lançar.
        var c = SampleCustomer();
        c.Phone.Should().NotBeNull();
        c.SetPhone(input);
        c.Phone.Should().BeNull();
    }

    // ---- Email confirmation (Fase 14) ------------------------------------

    [Fact]
    public void GenerateEmailConfirmationCode_Returns6Digits_AndSetsExpiry()
    {
        var c = SampleCustomer();
        c.IsEmailConfirmed.Should().BeFalse();

        var now = new DateTime(2026, 5, 22, 12, 0, 0, DateTimeKind.Utc);
        var code = c.GenerateEmailConfirmationCode(now);

        code.Length.Should().Be(6);
        code.Should().MatchRegex(@"^\d{6}$");
        c.EmailConfirmationCode.Should().Be(code);
        c.EmailConfirmationCodeExpiresAt.Should().Be(now.AddMinutes(30));
    }

    [Fact]
    public void ConfirmEmail_RightCode_MarksConfirmed_AndClearsCode()
    {
        var c = SampleCustomer();
        var now = new DateTime(2026, 5, 22, 12, 0, 0, DateTimeKind.Utc);
        var code = c.GenerateEmailConfirmationCode(now);

        c.ConfirmEmail(code, now.AddMinutes(5));

        c.IsEmailConfirmed.Should().BeTrue();
        c.EmailConfirmedAt.Should().Be(now.AddMinutes(5));
        c.EmailConfirmationCode.Should().BeNull();
        c.EmailConfirmationCodeExpiresAt.Should().BeNull();
    }

    [Fact]
    public void ConfirmEmail_WrongCode_Throws()
    {
        var c = SampleCustomer();
        var now = new DateTime(2026, 5, 22, 12, 0, 0, DateTimeKind.Utc);
        c.GenerateEmailConfirmationCode(now);

        Action act = () => c.ConfirmEmail("000000", now);
        act.Should().Throw<DomainException>().WithMessage("*inválido*");
    }

    [Fact]
    public void ConfirmEmail_Expired_Throws()
    {
        var c = SampleCustomer();
        var now = new DateTime(2026, 5, 22, 12, 0, 0, DateTimeKind.Utc);
        var code = c.GenerateEmailConfirmationCode(now);

        Action act = () => c.ConfirmEmail(code, now.AddMinutes(31));
        act.Should().Throw<DomainException>().WithMessage("*expirado*");
    }

    [Fact]
    public void ConfirmEmail_AlreadyConfirmed_Throws()
    {
        var c = SampleCustomer();
        c.MarkEmailAsConfirmed();
        Action act = () => c.ConfirmEmail("123456");
        act.Should().Throw<DomainException>().WithMessage("*já confirmado*");
    }
}
