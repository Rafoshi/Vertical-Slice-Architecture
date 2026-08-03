using MediatR;
using AuthService.Application.Common;

namespace AuthService.Application.UseCases.RevokeToken;

public sealed record RevokeTokenCommand(
    string RefreshToken
) : IRequest<Result<bool, string>>;
