using AuthService.Domain.Entities;

namespace AuthService.Domain.Ports;

/// <summary>
/// Secondary Port for refresh token persistence.
/// Refresh tokens are opaque strings stored in the database (not JWTs),
/// enabling server-side revocation and reuse detection.
/// </summary>
public interface IRefreshTokenRepository
{
    Task<RefreshToken?> FindByTokenAsync(string token, CancellationToken ct = default);
    Task AddAsync(RefreshToken token, CancellationToken ct = default);

    /// <summary>
    /// Revokes all active refresh tokens for a user.
    /// Called when reuse detection triggers — entire token family is invalidated.
    /// </summary>
    Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
