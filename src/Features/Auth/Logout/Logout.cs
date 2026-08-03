// ═══════════════════════════════════════════════════════════════════════════════
// FEATURE: Logout
// Revokes a specific refresh token. Access token expires naturally (15 min).
// ═══════════════════════════════════════════════════════════════════════════════

using AuthService.Common;
using AuthService.Common.Extensions;
using AuthService.Infrastructure.Persistence;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Features.Auth.Logout;

// ── 1. Command ────────────────────────────────────────────────────────────────
public sealed record LogoutCommand(string RefreshToken)
    : IRequest<Result<bool, string>>;

// ── 2. Validator ──────────────────────────────────────────────────────────────
public sealed class LogoutValidator : AbstractValidator<LogoutCommand>
{
    public LogoutValidator() => RuleFor(x => x.RefreshToken).NotEmpty();
}

// ── 3. Handler ────────────────────────────────────────────────────────────────
public sealed class LogoutHandler(AuthDbContext db)
    : IRequestHandler<LogoutCommand, Result<bool, string>>
{
    public async Task<Result<bool, string>> Handle(LogoutCommand cmd, CancellationToken ct)
    {
        var token = await db.RefreshTokens
            .FirstOrDefaultAsync(t => t.Token == cmd.RefreshToken, ct);

        if (token is null || !token.IsActive)
            return "Token not found or already revoked.";

        token.Invalidate();
        await db.SaveChangesAsync(ct);
        return true;
    }
}

// ── 4. Endpoint ───────────────────────────────────────────────────────────────
public sealed class LogoutEndpoint : IEndpointDefinition
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapDelete("/api/v1/auth/logout", async (
            LogoutCommand command,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.Match(
                onSuccess: _ => Results.NoContent(),
                onError: err => Results.Problem(
                    detail: err,
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Logout Failed"));
        })
        .WithTags("Auth")
        .WithSummary("Revoke a refresh token (logout)")
        .Produces(StatusCodes.Status204NoContent)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .RequireAuthorization();
    }
}
