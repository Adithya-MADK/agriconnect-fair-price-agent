using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FairPrice.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace FairPrice.Api.Services;

/// <summary>Minimal local auth stub: signs a short-lived token for a seeded demo user.</summary>
public class TokenService(SymmetricSecurityKey key)
{
    public const string Issuer = "fair-price-api";

    public string Create(User user) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        issuer: Issuer,
        audience: Issuer,
        claims:
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role)
        ],
        expires: DateTime.UtcNow.AddHours(8),
        signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));
}
