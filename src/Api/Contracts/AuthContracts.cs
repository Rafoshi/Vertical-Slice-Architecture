namespace AuthService.Api.Contracts;

/// <summary>
/// Request/Response contracts for the API layer.
/// These are pure DTOs — they decouple the HTTP wire format from the domain model.
/// Changing a field name here doesn't break domain logic.
/// </summary>

public sealed record RegisterRequest(
    string Email,
    string Password
);

public sealed record LoginRequest(
    string Email,
    string Password
);

public sealed record RefreshTokenRequest(
    string RefreshToken
);

public sealed record RevokeTokenRequest(
    string RefreshToken
);

public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    DateTimeOffset RefreshTokenExpiresAt
);

public sealed record RegisterResponse(
    Guid UserId,
    string Message
);

public sealed record ErrorResponse(
    string Error
);
