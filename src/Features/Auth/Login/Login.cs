// ═══════════════════════════════════════════════════════════════════════════════
// FEATURE: Login
// Authenticates a user and issues a JWT access token + opaque refresh token.
// ═══════════════════════════════════════════════════════════════════════════════

using AuthService.Common;
using AuthService.Common.Extensions;
using AuthService.Infrastructure.Persistence;
using AuthService.Infrastructure.Security;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuthService.Features.Auth.Login;

// ── Response DTO ──────────────────────────────────────────────────────────────
public sealed record TokenPair(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    DateTimeOffset RefreshTokenExpiresAt);

// ── 1. Command ────────────────────────────────────────────────────────────────
public sealed record LoginCommand(string Email, string Password)
    : IRequest<Result<TokenPair, string>>;

// ── 2. Validator ──────────────────────────────────────────────────────────────
public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

// ── 3. Handler ────────────────────────────────────────────────────────────────
public sealed class LoginHandler(
    AuthDbContext db,
    PasswordHasher hasher,
    JwtGenerator jwtGenerator,
    IOptions<JwtOptions> jwtOptions)
    : IRequestHandler<LoginCommand, Result<TokenPair, string>>
{
    public async Task<Result<TokenPair, string>> Handle(LoginCommand cmd, CancellationToken ct)
    {
        // Generic error prevents user enumeration attacks
        const string genericError = "Invalid credentials.";

        var emailResult = Email.Create(cmd.Email);
        if (emailResult.IsFailure) return genericError;

        // Query: includes Email as value object conversion
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.Email == emailResult.Value!.Value, ct);

        if (user is null) return genericError;
        if (!hasher.Verify(cmd.Password, user.Password)) return genericError;

        // Generate token pair
        var accessToken = jwtGenerator.GenerateAccessToken(user);
        var rawRefreshToken = jwtGenerator.GenerateRefreshToken();

        var refreshToken = Domain.RefreshToken.Create(
            user.Id, rawRefreshToken, jwtOptions.Value.RefreshTokenExpirationDays);

        db.RefreshTokens.Add(refreshToken);
        await db.SaveChangesAsync(ct);

        return new TokenPair(
            AccessToken: accessToken,
            RefreshToken: rawRefreshToken,
            AccessTokenExpiresAt: DateTimeOffset.UtcNow.AddMinutes(jwtOptions.Value.AccessTokenExpirationMinutes),
            RefreshTokenExpiresAt: refreshToken.ExpiresAt);
    }
}

// ── 4. Endpoint ───────────────────────────────────────────────────────────────
public sealed class LoginEndpoint : IEndpointDefinition
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/auth/login", async (
            LoginCommand command,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.Match(
                onSuccess: pair => Results.Ok(pair),
                onError: err => Results.Problem(
                    detail: err,
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Authentication Failed"));
        })
        .WithTags("Auth")
        .WithSummary("Authenticate and receive JWT tokens")
        .Produces<TokenPair>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status401Unauthorized)
        .AllowAnonymous();
    }
}
