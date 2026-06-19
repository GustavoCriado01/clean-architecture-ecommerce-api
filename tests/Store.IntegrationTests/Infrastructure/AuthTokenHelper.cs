using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Store.IntegrationTests.Infrastructure;

public static class AuthTokenHelper
{
    public static string IssueToken(string role, Guid? userId = null, string? email = null)
        => IssueToken(new[] { role }, userId, email);

    public static string IssueToken(IReadOnlyCollection<string> roles, Guid? userId = null, string? email = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(CustomWebApplicationFactory.TestJwtKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var subject = (userId ?? Guid.NewGuid()).ToString();
        var mail = email ?? $"{roles.First().ToLowerInvariant()}@example.com";

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject),
            new(JwtRegisteredClaimNames.Email, mail),
            new(ClaimTypes.NameIdentifier, subject),
            new(ClaimTypes.Email, mail),
            new(ClaimTypes.Name, $"{roles.First()} Test"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var token = new JwtSecurityToken(
            issuer: CustomWebApplicationFactory.TestJwtIssuer,
            audience: CustomWebApplicationFactory.TestJwtAudience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static string CustomerToken(Guid? userId = null, string? email = null)
        => IssueToken("Customer", userId, email);

    /// <summary>
    /// Token de admin completo (Administrator) — carrega "Admin" (marcador de staff)
    /// + "Administrator" (role com todas as permissões). É o equivalente ao admin
    /// que existia antes do RBAC.
    /// </summary>
    public static string AdminToken(Guid? userId = null, string? email = null)
        => IssueToken(new[] { "Admin", "Administrator" }, userId, email);

    /// <summary>Token de staff com um perfil específico (Support/Finance/Logistics/Administrator/Auditor).</summary>
    public static string StaffToken(string adminRole, Guid? userId = null, string? email = null)
        => IssueToken(new[] { "Admin", adminRole }, userId, email);

    /// <summary>Token de Auditor — acesso exclusivo à trilha de auditoria.</summary>
    public static string AuditorToken(Guid? userId = null, string? email = null)
        => IssueToken(new[] { "Admin", "Auditor" }, userId, email);
}
