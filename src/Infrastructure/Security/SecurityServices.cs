using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AuthService.Common;
using AuthService.Domain;
using AuthService.Features.Auth.Login;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using BC = BCrypt.Net.BCrypt;

namespace AuthService.Infrastructure.Security;

/// <summary>
/// JWT options — bound from appsettings.json "Jwt" section.
/// Strongly typed: no magic strings in configuration reads.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Secret { get; init; } = string.Empty;
    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public int AccessTokenExpirationMinutes { get; init; } = 15;
    public int RefreshTokenExpirationDays { get; init; } = 7;
}

/// <summary>
/// Concrete JWT generator — no interface needed in VSA.
/// In Hexagonal, this implemented ITokenGenerator. In VSA, it's injected directly
/// into feature handlers. If you need to swap algorithms, change this class.
/// </summary>
public sealed class JwtGenerator(IOptions<JwtOptions> opts)
{
    public string GenerateAccessToken(User user)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, user.Role),
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opts.Value.Secret));
        var token = new JwtSecurityToken(
            issuer: opts.Value.Issuer,
            audience: opts.Value.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(opts.Value.AccessTokenExpirationMinutes),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
}

/// <summary>
/// BCrypt password hasher — injected directly into feature handlers.
/// Work factor 12: current industry standard (safe vs. CPU cost balance).
/// </summary>
public sealed class PasswordHasher
{
    private const int WorkFactor = 12;

    public HashedPassword Hash(string plain) =>
        new(BC.HashPassword(plain, workFactor: WorkFactor));

    public bool Verify(string plain, HashedPassword hashed) =>
        BC.Verify(plain, hashed.Value);
}
