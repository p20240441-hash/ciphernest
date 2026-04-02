using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CipherNest.Web.Models;
using Microsoft.IdentityModel.Tokens;

namespace CipherNest.Web.Services;

public sealed class JwtTokenService
{
    public string CreateAccessToken(ApplicationUser user, IConfiguration config)
    {
        var key = config["Jwt:Key"];
        if (string.IsNullOrEmpty(key) || key.Length < 32)
            throw new InvalidOperationException("Jwt:Key must be at least 32 characters. Set Jwt__Key in production.");

        var issuer = config["Jwt:Issuer"] ?? "CipherNest";
        var audience = config["Jwt:Audience"] ?? "CipherNest.Api";
        var minutes = int.TryParse(config["Jwt:AccessTokenMinutes"], out var m) ? m : 60;

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var creds = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new(ClaimTypes.NameIdentifier, user.Id),
        };

        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            expires: DateTime.UtcNow.AddMinutes(minutes),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
