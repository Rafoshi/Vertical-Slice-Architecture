using MediatR;
using AuthService.Application.Common;
using AuthService.Application.UseCases.LoginUser;
using AuthService.Domain.Ports;
using Microsoft.Extensions.Options;
using DomainRefreshToken = AuthService.Domain.Entities.RefreshToken;

namespace AuthService.Application.UseCases.RefreshToken;

/// <summary>
/// Handles refresh token rotation with reuse detection.
///
/// SECURITY MODEL:
/// - Each refresh token can only be used once (rotation)
/// - When a revoked token is replayed (reuse detected), ALL tokens for
///   that user are revoked, forcing a full re-login (family invalidation)
/// - This detects token theft: if the attacker uses the stolen token after
///   the legitimate user already rotated it, the reuse is detected
/// </summary>
public sealed class RefreshTokenHandler(
    IUserRepository users,
    IRefreshTokenRepository tokens,
    ITokenGenerator generator,
    IOptions<JwtOptions> jwtOptions)
    : IRequestHandler<RefreshTokenCommand, Result<TokenPair, string>>
{
    public async Task<Result<TokenPair, string>> Handle(RefreshTokenCommand cmd, CancellationToken ct)
    {
        // 1. Look up the token in the database
        var storedToken = await tokens.FindByTokenAsync(cmd.RefreshToken, ct);

        if (storedToken is null)
            return "Invalid refresh token.";

        // 2. REUSE DETECTION: token was already used (revoked) but someone is replaying it
        if (storedToken.IsRevoked)
        {
            // Revoke ALL tokens for this user — potential token theft
            await tokens.RevokeAllForUserAsync(storedToken.UserId, ct);
            await tokens.SaveChangesAsync(ct);
            return "Refresh token has been revoked. Please log in again.";
        }

        // 3. Check expiry
        if (storedToken.IsExpired)
            return "Refresh token has expired. Please log in again.";

        // 4. Get the user
        var user = await users.FindByIdAsync(storedToken.UserId, ct);
        if (user is null)
            return "User not found.";

        // 5. Rotate: revoke old token, generate new pair
        var newRefreshTokenValue = generator.GenerateRefreshToken();
        storedToken.Revoke(replacedByToken: newRefreshTokenValue);

        var newRefreshToken = DomainRefreshToken.Create(
            user.Id,
            newRefreshTokenValue,
            jwtOptions.Value.RefreshTokenExpirationDays);

        var newAccessToken = generator.GenerateAccessToken(user);

        await tokens.AddAsync(newRefreshToken, ct);
        await tokens.SaveChangesAsync(ct);

        return new TokenPair(
            AccessToken: newAccessToken,
            RefreshToken: newRefreshTokenValue,
            AccessTokenExpiresAt: DateTimeOffset.UtcNow.AddMinutes(jwtOptions.Value.AccessTokenExpirationMinutes),
            RefreshTokenExpiresAt: newRefreshToken.ExpiresAt
        );
    }
}
