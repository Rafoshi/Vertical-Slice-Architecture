using MediatR;
using AuthService.Application.Common;
using AuthService.Application.UseCases.LoginUser;

namespace AuthService.Application.UseCases.RefreshToken;

public sealed record RefreshTokenCommand(
    string RefreshToken
) : IRequest<Result<TokenPair, string>>;
