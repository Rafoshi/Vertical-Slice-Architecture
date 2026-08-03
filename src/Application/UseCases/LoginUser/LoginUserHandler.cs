using MediatR;
using AuthService.Application.Common;
using AuthService.Application.UseCases.LoginUser;
using AuthService.Domain.Ports;
using AuthService.Domain.ValueObjects;
using Microsoft.Extensions.Options;
using DomainRefreshToken = AuthService.Domain.Entities.RefreshToken;

namespace AuthService.Application.UseCases.LoginUser;

/// <summary>
/// Handles login: validates credentials and issues a JWT access token + opaque refresh token.
/// Refresh token is stored in the database to enable revocation and reuse detection.
/// </summary>
public sealed class LoginUserHandler(
    IUserRepository users,
    IRefreshTokenRepository tokens,
    IPasswordHasher hasher,
    ITokenGenerator generator,
    IOptions<JwtOptions> jwtOptions)
    : IRequestHandler<LoginUserCommand, Result<TokenPair, string>>
{
    public async Task<Result<TokenPair, string>> Handle(LoginUserCommand cmd, CancellationToken ct)
    {
        // 1. Validate email format
        var emailResult = Email.Create(cmd.Email);
        if (emailResult.IsFailure)
            return "Invalid credentials."; // Generic message to prevent user enumeration

        // 2. Find user (use generic error to prevent user enumeration attacks)
        var user = await users.FindByEmailAsync(emailResult.Value!, ct);
        if (user is null)
            return "Invalid credentials.";

        // 3. Verify password
        if (!hasher.Verify(cmd.Password, user.Password))
            return "Invalid credentials.";

        // 4. Generate token pair
        var accessToken = generator.GenerateAccessToken(user);
        var refreshTokenValue = generator.GenerateRefreshToken();

        // 5. Persist the refresh token
        var refreshToken = DomainRefreshToken.Create(
            user.Id,
            refreshTokenValue,
            jwtOptions.Value.RefreshTokenExpirationDays);

        await tokens.AddAsync(refreshToken, ct);
        await tokens.SaveChangesAsync(ct);

        return new TokenPair(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            AccessTokenExpiresAt: DateTimeOffset.UtcNow.AddMinutes(jwtOptions.Value.AccessTokenExpirationMinutes),
            RefreshTokenExpiresAt: refreshToken.ExpiresAt
        );
    }
}

/// <summary>
/// Strongly-typed JWT configuration options.
/// Bound from appsettings.json "Jwt" section.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Secret { get; init; } = string.Empty;
    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public int AccessTokenExpirationMinutes { get; init; } = 15;
    public int RefreshTokenExpirationDays { get; init; } = 7;
}
