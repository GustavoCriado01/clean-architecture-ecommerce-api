using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Application.Common;

namespace Store.Infrastructure.Services.Vault;

/// <summary>
/// <see cref="ISecretProtector"/> com AES-256-GCM (criptografia autenticada). Envelope:
/// base64( nonce[12] | tag[16] | ciphertext ). Chave de <see cref="SecretProtectionOptions.Key"/>
/// (env var); em dev, deriva uma chave determinística de um seed fixo (com aviso) para que
/// o token cifrado continue decifrável entre restarts e entre API/Worker.
/// </summary>
internal sealed class AesGcmSecretProtector : ISecretProtector
{
    private const int NonceSize = 12; // AES-GCM padrão
    private const int TagSize = 16;

    private readonly byte[] _key;

    public AesGcmSecretProtector(
        IOptions<SecretProtectionOptions> options,
        ILogger<AesGcmSecretProtector> logger)
    {
        var configured = options.Value.Key;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            _key = Convert.FromBase64String(configured.Trim());
            if (_key.Length != 32)
                throw new InvalidOperationException("SecretProtection:Key deve ter 32 bytes (256 bits) em Base64.");
        }
        else
        {
            // DEV ONLY: chave determinística derivada de um seed fixo. NÃO use em produção.
            _key = SHA256.HashData(Encoding.UTF8.GetBytes("store-ecommerce-dev-secret-protection-v1"));
            logger.LogWarning(
                "SecretProtection:Key não configurada — usando chave de DESENVOLVIMENTO derivada. "
                + "Defina SecretProtection__Key (32 bytes Base64) em homologação/produção.");
        }
    }

    public string Protect(string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);

        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipher, tag);

        var envelope = new byte[NonceSize + TagSize + cipher.Length];
        Buffer.BlockCopy(nonce, 0, envelope, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, envelope, NonceSize, TagSize);
        Buffer.BlockCopy(cipher, 0, envelope, NonceSize + TagSize, cipher.Length);
        return Convert.ToBase64String(envelope);
    }

    public string Unprotect(string protectedValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedValue);

        var envelope = Convert.FromBase64String(protectedValue);
        if (envelope.Length < NonceSize + TagSize)
            throw new CryptographicException("Envelope de segredo inválido.");

        var nonce = envelope.AsSpan(0, NonceSize);
        var tag = envelope.AsSpan(NonceSize, TagSize);
        var cipher = envelope.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }
}
