namespace AuthService.Domain.ValueObjects;

/// <summary>
/// Wraps a BCrypt hash string as a strongly-typed value object.
/// Prevents accidentally passing a plain-text password where a hash is expected
/// (compile-time safety via the type system).
/// </summary>
public sealed record HashedPassword
{
    public string Value { get; }

    // Internal — only the IPasswordHasher infrastructure adapter creates these
    internal HashedPassword(string hash) => Value = hash;

    public static implicit operator string(HashedPassword p) => p.Value;
    public override string ToString() => Value;
}
