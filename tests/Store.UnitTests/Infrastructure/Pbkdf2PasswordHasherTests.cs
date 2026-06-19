using Store.Infrastructure.Security;

namespace Store.UnitTests.Infrastructure;

public sealed class Pbkdf2PasswordHasherTests
{
    [Fact]
    public void Hash_AndVerify_RoundTrip_Succeeds()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash = hasher.Hash("correct-horse-battery");

        hasher.Verify("correct-horse-battery", hash).Should().BeTrue();
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash = hasher.Hash("correct-password");

        hasher.Verify("wrong-password", hash).Should().BeFalse();
    }

    [Fact]
    public void Hash_TwoCallsSamePassword_ProduceDifferentHashes()
    {
        var hasher = new Pbkdf2PasswordHasher();

        hasher.Hash("same-password").Should().NotBe(hasher.Hash("same-password"));
    }

    [Fact]
    public void Verify_MalformedHash_ReturnsFalse()
    {
        var hasher = new Pbkdf2PasswordHasher();

        hasher.Verify("any", "not-a-valid-hash").Should().BeFalse();
        hasher.Verify("any", "100000.invalidbase64.alsobad").Should().BeFalse();
        hasher.Verify("any", string.Empty).Should().BeFalse();
    }
}
