using AuthService.Common;

namespace AuthService.Domain;

/// <summary>
/// User entity — shared data model used across all auth feature slices.
/// In VSA, domain entities are in a Common/Domain area, NOT split by layer.
/// Private setters preserve encapsulation; factory method is the only creation point.
/// </summary>
public sealed class User
{
    public Guid Id { get; private set; }
    public string Email { get; private set; } = default!;   // stored as string (EF handles it)
    public HashedPassword Password { get; private set; } = default!;
    public string Role { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    private readonly List<RefreshToken> _refreshTokens = [];
    public IReadOnlyList<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    private User() { }

    public static User Create(Email email, HashedPassword password, string role = Roles.User)
        => new()
        {
            Id = Guid.NewGuid(),
            Email = email.Value,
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

public static class Roles
{
    public const string User = "user";
    public const string Admin = "admin";
}
