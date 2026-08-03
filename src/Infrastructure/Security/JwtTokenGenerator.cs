using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AuthService.Application.UseCases.LoginUser;
using AuthService.Domain.Entities;
using AuthService.Domain.Ports;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.Infrastructure.Security;

/// <summary>
/// Secondary Adapter — implements ITokenGenerator using System.IdentityModel.Tokens.Jwt.
///
/// ACCESS TOKEN:  JWT, short-lived (15 min), stateless — validated via signature, no DB lookup.
/// REFRESH TOKEN: Opaque random bytes, long-lived (7 days), stored in DB — enables revocation.
///
/// Why not use JWT for refresh tokens?
/// JWTs cannot be revoked server-side without a blacklist (defeating the point of statelessness).
/// Opaque tokens stored in DB give us full control: revoke, rotate, and detect reuse.
/// </summary>
public sealed class JwtTokenGenerator(IOptions<JwtOptions> opts) : ITokenGenerator
{
    public string GenerateAccessToken(User user)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email.Value),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()), // Unique token ID
            new Claim(ClaimTypes.Role, user.Role),
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opts.Value.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: opts.Value.Issuer,
            audience: opts.Value.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(opts.Value.AccessTokenExpirationMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
        // 64 cryptographically random bytes → Base64 URL-safe string
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
}
