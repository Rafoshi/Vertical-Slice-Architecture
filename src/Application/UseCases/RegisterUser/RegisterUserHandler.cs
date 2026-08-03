using MediatR;
using AuthService.Application.Common;
using AuthService.Domain.Entities;
using AuthService.Domain.Ports;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.UseCases.RegisterUser;

/// <summary>
/// Handles the RegisterUserCommand.
/// Orchestrates domain objects and secondary ports to fulfil the use case.
/// Notice: NO direct dependency on EF Core, BCrypt, or JWT — only on ports (interfaces).
/// This makes this handler 100% unit-testable without any infrastructure setup.
/// </summary>
public sealed class RegisterUserHandler(
    IUserRepository users,
    IPasswordHasher hasher)
    : IRequestHandler<RegisterUserCommand, Result<Guid, string>>
{
    public async Task<Result<Guid, string>> Handle(RegisterUserCommand cmd, CancellationToken ct)
    {
        // 1. Validate & create Email value object (returns Result, not exception)
        var emailResult = Email.Create(cmd.Email);
        if (emailResult.IsFailure)
            return emailResult.Error!;

        var email = emailResult.Value!;

        // 2. Check uniqueness (business rule lives here, not in the repo)
        var alreadyExists = await users.ExistsWithEmailAsync(email, ct);
        if (alreadyExists)
            return $"Email '{email.Value}' is already registered.";

        // 3. Validate password strength
        if (string.IsNullOrWhiteSpace(cmd.Password) || cmd.Password.Length < 8)
            return "Password must be at least 8 characters.";

        // 4. Hash the password using the port (BCrypt under the hood, but we don't know that)
        var hashedPassword = hasher.Hash(cmd.Password);

        // 5. Create the domain entity via factory method
        var user = User.Create(email, hashedPassword);

        // 6. Persist via the secondary port
        await users.AddAsync(user, ct);
        await users.SaveChangesAsync(ct);

        return user.Id;
    }
}
