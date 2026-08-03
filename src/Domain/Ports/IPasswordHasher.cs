using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Domain.Ports;

/// <summary>
/// Secondary Port for password hashing.
/// The domain needs to hash and verify passwords, but the algorithm
/// (BCrypt, Argon2, PBKDF2) is an infrastructure detail.
/// </summary>
public interface IPasswordHasher
{
    /// <summary>Creates a HashedPassword from a plain-text password.</summary>
    HashedPassword Hash(string plainPassword);

    /// <summary>Verifies a plain-text password against a stored hash.</summary>
    bool Verify(string plainPassword, HashedPassword hashed);
}
