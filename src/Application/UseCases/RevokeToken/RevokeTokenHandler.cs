using MediatR;
using AuthService.Application.Common;
using AuthService.Domain.Ports;

namespace AuthService.Application.UseCases.RevokeToken;

/// <summary>
/// Handles logout by revoking a specific refresh token.
/// The access token will naturally expire (15 min) — no blacklist needed.
/// </summary>
public sealed class RevokeTokenHandler(
    IRefreshTokenRepository tokens)
    : IRequestHandler<RevokeTokenCommand, Result<bool, string>>
{
    public async Task<Result<bool, string>> Handle(RevokeTokenCommand cmd, CancellationToken ct)
    {
        var token = await tokens.FindByTokenAsync(cmd.RefreshToken, ct);

        if (token is null || !token.IsActive)
            return "Token not found or already revoked.";

        token.Invalidate();
        await tokens.SaveChangesAsync(ct);

        return true;
    }
}
