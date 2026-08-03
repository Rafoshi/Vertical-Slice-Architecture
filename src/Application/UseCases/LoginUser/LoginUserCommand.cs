using MediatR;
using AuthService.Application.Common;

namespace AuthService.Application.UseCases.LoginUser;

/// <summary>
/// Login response DTO — returned inside a Result on success.
/// Contains the JWT access token (short-lived, stateless) and
/// opaque refresh token (long-lived, stored in DB).
/// </summary>
public sealed record TokenPair(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    DateTimeOffset RefreshTokenExpiresAt
);

public sealed record LoginUserCommand(
    string Email,
    string Password
) : IRequest<Result<TokenPair, string>>;
