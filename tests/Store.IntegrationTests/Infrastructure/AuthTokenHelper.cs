using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Store.IntegrationTests.Infrastructure;

public static class AuthTokenHelper
{
    public static string IssueToken(string role, Guid? userId = null, string? email = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(CustomWebApplicationFactory.TestJwtKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var subject = (userId ?? Guid.NewGuid()).ToString();
        var mail = email ?? $"{role.ToLowerInvariant()}@example.com";

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject),
            new(JwtRegisteredClaimNames.Email, mail),
            new(ClaimTypes.NameIdentifier, subject),
            new(ClaimTypes.Email, mail),
            new(ClaimTypes.Role, role),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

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

    public static string AdminToken(Guid? userId = null, string? email = null)
        => IssueToken("Admin", userId, email);
}
