using AuthService.Domain.Entities;

namespace AuthService.Domain.Ports;

/// <summary>
/// Secondary Port for token generation.
/// Keeps the JWT implementation details (algorithms, signing keys) out of the domain.
/// </summary>
public interface ITokenGenerator
{
    /// <summary>
    /// Generates a short-lived (15 min) stateless JWT access token.
    /// Contains claims: sub, email, role.
    /// </summary>
    string GenerateAccessToken(User user);

    /// <summary>
    /// Generates an opaque, cryptographically random refresh token.
    /// This is a random byte string, NOT a JWT — must be stored in the database.
    /// </summary>
    string GenerateRefreshToken();
}
