using System.Security.Cryptography;
using System.Text;
using Store.Application.Abstractions.Security;

namespace Store.Infrastructure.Security;

/// <summary>
/// TOTP (RFC 6238) com HMAC-SHA1, código de 6 dígitos e passo de 30s — o padrão
/// dos apps autenticadores. A validação tolera ±1 janela para absorver pequenas
/// diferenças de relógio entre servidor e dispositivo.
/// </summary>
internal sealed class TotpService : ITotpService
{
    private const int StepSeconds = 30;
    private const int Digits = 6;
    private const int SecretBytes = 20; // 160 bits (recomendado p/ HMAC-SHA1)
    private static readonly DateTime UnixEpoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public string GenerateSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(SecretBytes);
        return Base32.Encode(bytes);
    }

    public string BuildOtpAuthUri(string secret, string accountName, string issuer)
    {
        var issuerEnc = Uri.EscapeDataString(issuer);
        var accountEnc = Uri.EscapeDataString(accountName);
        return $"otpauth://totp/{issuerEnc}:{accountEnc}"
             + $"?secret={secret}&issuer={issuerEnc}&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
    }

    public bool VerifyCode(string secret, string code, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(code))
            return false;

        code = code.Trim();
        if (code.Length != Digits || !code.All(char.IsDigit))
            return false;

        byte[] key;
        try { key = Base32.Decode(secret); }
        catch { return false; }

        var counter = (long)Math.Floor((utcNow.ToUniversalTime() - UnixEpoch).TotalSeconds / StepSeconds);

        // ±1 janela (RFC 6238 §6): absorve clock skew sem alargar demais a brecha.
        for (var offset = -1; offset <= 1; offset++)
        {
            var candidate = ComputeCode(key, counter + offset);
            // Comparação em tempo constante para não vazar timing.
            if (CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(candidate), Encoding.ASCII.GetBytes(code)))
                return true;
        }
        return false;
    }

    private static string ComputeCode(byte[] key, long counter)
    {
        var counterBytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(counterBytes);

        using var hmac = new HMACSHA1(key);
        var hash = hmac.ComputeHash(counterBytes);

        // Dynamic truncation (RFC 4226 §5.3).
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24)
                   | ((hash[offset + 1] & 0xFF) << 16)
                   | ((hash[offset + 2] & 0xFF) << 8)
                   | (hash[offset + 3] & 0xFF);

        var otp = binary % (int)Math.Pow(10, Digits);
        return otp.ToString().PadLeft(Digits, '0');
    }
}

/// <summary>Base32 (RFC 4648) sem padding — formato dos segredos de apps autenticadores.</summary>
internal static class Base32
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Encode(byte[] data)
    {
        if (data.Length == 0) return string.Empty;
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0, bitsLeft = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                bitsLeft -= 5;
                sb.Append(Alphabet[(buffer >> bitsLeft) & 0x1F]);
            }
        }
        if (bitsLeft > 0)
            sb.Append(Alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);
        return sb.ToString();
    }

    public static byte[] Decode(string input)
    {
        input = input.Trim().TrimEnd('=').ToUpperInvariant().Replace(" ", string.Empty);
        if (input.Length == 0) return Array.Empty<byte>();

        var output = new List<byte>(input.Length * 5 / 8);
        int buffer = 0, bitsLeft = 0;
        foreach (var c in input)
        {
            var index = Alphabet.IndexOf(c);
            if (index < 0) throw new FormatException($"Caractere Base32 inválido: '{c}'.");
            buffer = (buffer << 5) | index;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                output.Add((byte)((buffer >> bitsLeft) & 0xFF));
            }
        }
        return output.ToArray();
    }
}
