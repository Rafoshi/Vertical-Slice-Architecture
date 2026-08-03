using AuthService.Domain.Ports;
using AuthService.Domain.ValueObjects;
using BC = BCrypt.Net.BCrypt;

namespace AuthService.Infrastructure.Security;

/// <summary>
/// Secondary Adapter — implements IPasswordHasher using BCrypt.
/// BCrypt is intentionally slow (work factor), making brute-force attacks expensive.
/// Work factor 12 is the current industry recommendation (balances security vs. CPU cost).
/// Changing the algorithm only requires a new class implementing IPasswordHasher.
/// </summary>
public sealed class BcryptPasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 12;

    public HashedPassword Hash(string plainPassword)
    {
        var hash = BC.HashPassword(plainPassword, workFactor: WorkFactor);
        return new HashedPassword(hash);
    }

    public bool Verify(string plainPassword, HashedPassword hashed)
        => BC.Verify(plainPassword, hashed.Value);
}
