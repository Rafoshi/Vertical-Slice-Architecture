using MediatR;
using AuthService.Application.Common;

namespace AuthService.Application.UseCases.RegisterUser;

/// <summary>
/// Command (write operation) — carries the data needed to register a new user.
/// Record type: immutable by default, value equality, perfect for commands.
/// Returns Result&lt;Guid, string&gt;: the new user's ID on success, or an error message on failure.
/// </summary>
public sealed record RegisterUserCommand(
    string Email,
    string Password
) : IRequest<Result<Guid, string>>;
