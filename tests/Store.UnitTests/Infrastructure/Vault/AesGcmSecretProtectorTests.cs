using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Store.Application.Common;
using Store.Infrastructure.Services.Vault;

namespace Store.UnitTests.Infrastructure.Vault;

/// <summary>
/// Proteção de segredos em repouso (ADR-054): AES-GCM autenticado. Round-trip,
/// não-determinismo do nonce e detecção de adulteração.
/// </summary>
public class AesGcmSecretProtectorTests
{
    private static AesGcmSecretProtector Build(string? key = null) =>
        new(Options.Create(new SecretProtectionOptions { Key = key }),
            NullLogger<AesGcmSecretProtector>.Instance);

    [Fact]
    public void Protect_Then_Unprotect_ReturnsOriginal()
    {
        var protector = Build();
        const string secret = "ey.super-secret.oauth-token-123";

        var protectedValue = protector.Protect(secret);

        protectedValue.Should().NotBe(secret);
        protector.Unprotect(protectedValue).Should().Be(secret);
    }

    [Fact]
    public void Protect_SamePlaintext_ProducesDifferentEnvelopes()
    {
        var protector = Build();

        var a = protector.Protect("same");
        var b = protector.Protect("same");

        a.Should().NotBe(b); // nonce aleatório por chamada
        protector.Unprotect(a).Should().Be("same");
        protector.Unprotect(b).Should().Be("same");
    }

    [Fact]
    public void Unprotect_TamperedEnvelope_Throws()
    {
        var protector = Build();
        var bytes = Convert.FromBase64String(protector.Protect("secret"));
        bytes[^1] ^= 0xFF; // corrompe o ciphertext → tag GCM não valida
        var tampered = Convert.ToBase64String(bytes);

        var act = () => protector.Unprotect(tampered);

        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void ConfiguredKey_RoundTrips()
    {
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var protector = Build(key);

        protector.Unprotect(protector.Protect("x")).Should().Be("x");
    }

    [Fact]
    public void InvalidKeyLength_Throws()
    {
        var shortKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

        var act = () => Build(shortKey);

        act.Should().Throw<InvalidOperationException>();
    }
}
