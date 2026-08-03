using AuthService.Domain.ValueObjects;

namespace AuthService.Domain.Entities;

/// <summary>
/// Core domain aggregate representing an authenticated user.
/// Private setters enforce that all mutations go through domain methods,
/// ensuring invariants are never violated from the outside.
/// </summary>
public sealed class User
{
    public Guid Id { get; private set; }
    public Email Email { get; private set; } = default!;
    public HashedPassword Password { get; private set; } = default!;
    public string Role { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    // Navigation property — EF Core populates this
    private readonly List<RefreshToken> _refreshTokens = [];
    public IReadOnlyList<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    // Required for EF Core materialization
    private User() { }

    /// <summary>
    /// Factory method — the ONLY way to create a valid User.
    /// Ensures all required fields are set and CreatedAt is always UTC.
    /// </summary>
    public static User Create(Email email, HashedPassword password, string role = Roles.User)
        => new()
        {
            Id = Guid.NewGuid(),
            Email = email,
            Password = password,
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow
        };

    public void UpdatePassword(HashedPassword newPassword)
    {
        Password = newPassword;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

/// <summary>
/// Centralized role constants to avoid magic strings scattered across the codebase.
/// </summary>
public static class Roles
{
    public const string User = "user";
    public const string Admin = "admin";
}
