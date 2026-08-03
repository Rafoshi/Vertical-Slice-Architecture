namespace AuthService.Domain.Entities;

/// <summary>
/// Represents a stored, opaque refresh token.
/// Opaque (random bytes) rather than JWT: cannot be decoded, must be looked up in DB.
/// Token rotation + reuse detection: when used, a new token replaces it;
/// if a revoked token is replayed, the entire family is invalidated.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }

    /// <summary>The opaque token value stored as a hash in production (Phase 2).</summary>
    public string Token { get; private set; } = default!;

    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>
    /// When a token is rotated, the replacement token's value is stored here.
    /// If this field is set AND the token is still "active", it means reuse was detected.
    /// </summary>
    public string? ReplacedByToken { get; private set; }

    public bool IsExpired => DateTimeOffset.UtcNow >= ExpiresAt;
    public bool IsRevoked => RevokedAt is not null;
    public bool IsActive => !IsRevoked && !IsExpired;

    // Navigation property
    public User User { get; private set; } = default!;

    // Required for EF Core
    private RefreshToken() { }

    public static RefreshToken Create(Guid userId, string token, int expirationDays)
        => new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = token,
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(expirationDays)
        };

    /// <summary>
    /// Marks this token as revoked and records what replaced it (for rotation tracking).
    /// </summary>
    public void Revoke(string? replacedByToken = null)
    {
        RevokedAt = DateTimeOffset.UtcNow;
        ReplacedByToken = replacedByToken;
    }

    /// <summary>
    /// Revokes this token without issuing a replacement (e.g., logout).
    /// </summary>
    public void Invalidate() => Revoke();
}
