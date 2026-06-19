using System.Security.Cryptography;
using Store.Application.Abstractions.Security;

namespace Store.Infrastructure.Security;

/// <summary>
/// PBKDF2-SHA256 password hasher. Stores hashes in the format
/// <c>{iterations}.{saltBase64}.{hashBase64}</c>. No external dependencies —
/// uses only <c>System.Security.Cryptography</c>.
/// </summary>
internal sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;   // 128-bit
    private const int HashSize = 32;   // 256-bit
    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    // Hash fictício, com o MESMO custo (iterações/tamanho) de um hash real, usado
    // pelo VerifyDummy para equalizar o tempo de login quando o usuário não existe.
    private static readonly byte[] DummySalt = new byte[SaltSize];
    private static readonly byte[] DummyHash = Rfc2898DeriveBytes.Pbkdf2(
        "anti-timing-dummy", DummySalt, Iterations, Algorithm, HashSize);

    public bool VerifyDummy(string plainPassword)
    {
        // Trabalho idêntico ao Verify (mesma PBKDF2), descartando o resultado.
        var actual = Rfc2898DeriveBytes.Pbkdf2(
            plainPassword ?? string.Empty, DummySalt, Iterations, Algorithm, HashSize);
        CryptographicOperations.FixedTimeEquals(actual, DummyHash);
        return false;
    }

    public string Hash(string plainPassword)
    {
        if (string.IsNullOrWhiteSpace(plainPassword))
            throw new ArgumentException("Senha não pode ser vazia.", nameof(plainPassword));

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(plainPassword, salt, Iterations, Algorithm, HashSize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string plainPassword, string storedHash)
    {
        if (string.IsNullOrEmpty(plainPassword) || string.IsNullOrEmpty(storedHash))
            return false;

        var parts = storedHash.Split('.', 3);
        if (parts.Length != 3) return false;
        if (!int.TryParse(parts[0], out var iterations) || iterations <= 0) return false;

        byte[] salt, expected;
        try
        {
            salt = Convert.FromBase64String(parts[1]);
            expected = Convert.FromBase64String(parts[2]);
        }
        catch (FormatException)
        {
            return false;
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(plainPassword, salt, iterations, Algorithm, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
