using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Store.Domain.Admin;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class TwoFactorEndpointsTests : IntegrationTestBase
{
    public TwoFactorEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private const string Password = "Secret123!";

    // ---- Helpers ----------------------------------------------------------

    private async Task<(Guid id, string email, string secret)> EnableTwoFactorAsync()
    {
        var (id, email) = await AdminSeeder.SeedAsync(Factory, AdminRole.Administrator, password: Password);

        AsAdmin(id);
        var setup = await (await Client.PostAsync("/api/admin/auth/2fa/setup", null))
            .Content.ReadFromJsonAsync<SetupResponse>(JsonOptions);

        var confirm = await Client.PostAsJsonAsync("/api/admin/auth/2fa/confirm",
            new { Code = Totp.Code(setup!.Secret, DateTime.UtcNow) });
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);

        Anonymous();
        return (id, email, setup.Secret);
    }

    private async Task<ChallengeResponse> LoginExpectingChallengeAsync(string email)
    {
        Anonymous();
        var resp = await Client.PostAsJsonAsync("/api/admin/auth/login", new { Email = email, Password });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var challenge = await resp.Content.ReadFromJsonAsync<ChallengeResponse>(JsonOptions);
        challenge!.TwoFactorRequired.Should().BeTrue();
        challenge.ChallengeToken.Should().NotBeNullOrWhiteSpace();
        return challenge;
    }

    // ---- Tests ------------------------------------------------------------

    [Fact]
    public async Task FullFlow_Setup_Confirm_Login_VerifyWithTotp_Succeeds()
    {
        var (_, email, secret) = await EnableTwoFactorAsync();

        var challenge = await LoginExpectingChallengeAsync(email);

        // Código TOTP atual conclui o login.
        var verify = await Client.PostAsJsonAsync("/api/admin/auth/2fa",
            new { challenge.ChallengeToken, Code = Totp.Code(secret, DateTime.UtcNow) });
        verify.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = await verify.Content.ReadFromJsonAsync<AdminSession>(JsonOptions);
        session!.Token.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Login_VerifyWithWrongCode_Returns401_WithSpecificCode()
    {
        var (_, email, _) = await EnableTwoFactorAsync();
        var challenge = await LoginExpectingChallengeAsync(email);

        var verify = await Client.PostAsJsonAsync("/api/admin/auth/2fa",
            new { challenge.ChallengeToken, Code = "000000" });

        verify.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var problem = await verify.Content.ReadFromJsonAsync<CodeProblem>(JsonOptions);
        problem!.Code.Should().Be("invalid_2fa_code");
    }

    [Fact]
    public async Task Confirm_ReturnsBackupCodes_UsableOnceAtLogin()
    {
        var (id, email) = await AdminSeeder.SeedAsync(Factory, AdminRole.Administrator, password: Password);

        AsAdmin(id);
        var setup = await (await Client.PostAsync("/api/admin/auth/2fa/setup", null))
            .Content.ReadFromJsonAsync<SetupResponse>(JsonOptions);
        var confirmed = await (await Client.PostAsJsonAsync("/api/admin/auth/2fa/confirm",
                new { Code = Totp.Code(setup!.Secret, DateTime.UtcNow) }))
            .Content.ReadFromJsonAsync<ConfirmResponse>(JsonOptions);
        confirmed!.BackupCodes.Should().HaveCount(10);

        var backupCode = confirmed.BackupCodes[0];

        // 1ª vez: o código de backup conclui o login.
        var challenge1 = await LoginExpectingChallengeAsync(email);
        var ok = await Client.PostAsJsonAsync("/api/admin/auth/2fa",
            new { challenge1.ChallengeToken, Code = backupCode });
        ok.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2ª vez: o mesmo código de backup já foi consumido => 401.
        var challenge2 = await LoginExpectingChallengeAsync(email);
        var reused = await Client.PostAsJsonAsync("/api/admin/auth/2fa",
            new { challenge2.ChallengeToken, Code = backupCode });
        reused.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Disable_RemovesTwoFactor_LoginReturnsSessionDirectly()
    {
        var (id, email, secret) = await EnableTwoFactorAsync();

        AsAdmin(id);
        var disable = await Client.PostAsJsonAsync("/api/admin/auth/2fa/disable",
            new { Code = Totp.Code(secret, DateTime.UtcNow) });
        disable.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Sem 2FA, o login volta a emitir a sessão direto (sem desafio).
        Anonymous();
        var resp = await Client.PostAsJsonAsync("/api/admin/auth/login", new { Email = email, Password });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = await resp.Content.ReadFromJsonAsync<AdminSession>(JsonOptions);
        session!.Token.Should().NotBeNullOrWhiteSpace();
    }

    private sealed record SetupResponse(string Secret, string OtpAuthUri);
    private sealed record ConfirmResponse(List<string> BackupCodes);
    private sealed record ChallengeResponse(bool TwoFactorRequired, string ChallengeToken, DateTime ExpiresAt);
    private sealed record AdminSession(string Token, string Role, bool MustChangePassword);
    private sealed record CodeProblem(string Title, string Detail, string Code);
}

/// <summary>Cálculo de TOTP (RFC 6238) só para os testes — espelha o TotpService.</summary>
internal static class Totp
{
    private static readonly DateTime Epoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static string Code(string base32Secret, DateTime utc)
    {
        var key = Base32Decode(base32Secret);
        var counter = (long)Math.Floor((utc.ToUniversalTime() - Epoch).TotalSeconds / 30);
        var counterBytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(counterBytes);

        using var hmac = new HMACSHA1(key);
        var hash = hmac.ComputeHash(counterBytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24)
                   | ((hash[offset + 1] & 0xFF) << 16)
                   | ((hash[offset + 2] & 0xFF) << 8)
                   | (hash[offset + 3] & 0xFF);
        return (binary % 1_000_000).ToString().PadLeft(6, '0');
    }

    private static byte[] Base32Decode(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        input = input.Trim().TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>(input.Length * 5 / 8);
        int buffer = 0, bitsLeft = 0;
        foreach (var c in input)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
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
