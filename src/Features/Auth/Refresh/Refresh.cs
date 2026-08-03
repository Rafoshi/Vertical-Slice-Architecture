// ═══════════════════════════════════════════════════════════════════════════════
// FEATURE: RefreshToken
// Rotates the refresh token and issues a new token pair.
// Implements reuse detection: replayed revoked token revokes entire token family.
// ═══════════════════════════════════════════════════════════════════════════════

using AuthService.Common;
using AuthService.Common.Extensions;
using AuthService.Features.Auth.Login;
using AuthService.Infrastructure.Persistence;
using AuthService.Infrastructure.Security;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuthService.Features.Auth.Refresh;

// ── 1. Command ────────────────────────────────────────────────────────────────
public sealed record RefreshCommand(string RefreshToken)
    : IRequest<Result<TokenPair, string>>;

// ── 2. Validator ──────────────────────────────────────────────────────────────
public sealed class RefreshValidator : AbstractValidator<RefreshCommand>
{
    public RefreshValidator() => RuleFor(x => x.RefreshToken).NotEmpty();
}

// ── 3. Handler ────────────────────────────────────────────────────────────────
public sealed class RefreshHandler(
    AuthDbContext db,
    JwtGenerator jwtGenerator,
    IOptions<JwtOptions> jwtOptions)
    : IRequestHandler<RefreshCommand, Result<TokenPair, string>>
{
    public async Task<Result<TokenPair, string>> Handle(RefreshCommand cmd, CancellationToken ct)
    {
        var stored = await db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Token == cmd.RefreshToken, ct);

        if (stored is null)
            return "Invalid refresh token.";

        // REUSE DETECTION: already revoked → potential token theft → nuke everything
        if (stored.IsRevoked)
        {
            var allTokens = await db.RefreshTokens
                .Where(t => t.UserId == stored.UserId && t.RevokedAt == null)
                .ToListAsync(ct);

            foreach (var t in allTokens) t.Invalidate();
            await db.SaveChangesAsync(ct);

            return "Token reuse detected. All sessions have been revoked. Please log in again.";
        }

        if (stored.IsExpired)
            return "Refresh token has expired. Please log in again.";

        // Rotate: revoke old, issue new
        var newRaw = jwtGenerator.GenerateRefreshToken();
        stored.Revoke(replacedByToken: newRaw);

        var newRefresh = Domain.RefreshToken.Create(
            stored.UserId, newRaw, jwtOptions.Value.RefreshTokenExpirationDays);

        db.RefreshTokens.Add(newRefresh);
        await db.SaveChangesAsync(ct);

        return new TokenPair(
            AccessToken: jwtGenerator.GenerateAccessToken(stored.User),
            RefreshToken: newRaw,
            AccessTokenExpiresAt: DateTimeOffset.UtcNow.AddMinutes(jwtOptions.Value.AccessTokenExpirationMinutes),
            RefreshTokenExpiresAt: newRefresh.ExpiresAt);
    }
}

// ── 4. Endpoint ───────────────────────────────────────────────────────────────
public sealed class RefreshEndpoint : IEndpointDefinition
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/auth/refresh", async (
            RefreshCommand command,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.Match(
                onSuccess: pair => Results.Ok(pair),
                onError: err => Results.Problem(
                    detail: err,
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Token Refresh Failed"));
        })
        .WithTags("Auth")
        .WithSummary("Rotate refresh token and receive a new token pair")
        .Produces<TokenPair>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status401Unauthorized)
        .AllowAnonymous();
    }
}
