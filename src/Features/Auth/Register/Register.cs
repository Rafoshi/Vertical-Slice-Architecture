// ═══════════════════════════════════════════════════════════════════════════════
// FEATURE: Register
// Everything needed to register a user lives in this ONE file.
// Pattern: static outer class groups Command + Validator + Handler + Endpoint.
// ═══════════════════════════════════════════════════════════════════════════════

using AuthService.Common;
using AuthService.Common.Extensions;
using AuthService.Infrastructure.Persistence;
using AuthService.Infrastructure.Security;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Features.Auth.Register;

// ── 1. Command (what the feature needs as input) ─────────────────────────────
public sealed record RegisterCommand(string Email, string Password)
    : IRequest<Result<Guid, string>>;

// ── 2. Validator (FluentValidation — runs via MediatR pipeline, not in handler) ──
public sealed class RegisterValidator : AbstractValidator<RegisterCommand>
{
    public RegisterValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Invalid email format.")
            .MaximumLength(254).WithMessage("Email cannot exceed 254 characters.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");
    }
}

// ── 3. Handler (pure business logic — accesses DbContext directly, no repo layer) ─
public sealed class RegisterHandler(
    AuthDbContext db,
    PasswordHasher hasher)
    : IRequestHandler<RegisterCommand, Result<Guid, string>>
{
    public async Task<Result<Guid, string>> Handle(RegisterCommand cmd, CancellationToken ct)
    {
        // Validate email as a value object
        var emailResult = Email.Create(cmd.Email);
        if (emailResult.IsFailure) return emailResult.Error!;
        var email = emailResult.Value!;

        // Check uniqueness — business rule lives in the handler, not a generic repository
        var exists = await db.Users
            .AnyAsync(u => u.Email == email.Value, ct);

        if (exists) return $"Email '{email.Value}' is already registered.";

        // Hash + create
        var hashed = hasher.Hash(cmd.Password);
        var user = Domain.User.Create(email, hashed);

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        return user.Id;
    }
}

// ── 4. Endpoint (HTTP wire-up — maps HTTP ↔ MediatR) ──────────────────────────
public sealed class RegisterEndpoint : IEndpointDefinition
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/auth/register", async (
            RegisterCommand command,
            ISender sender,
            CancellationToken ct) =>
        {
            var result = await sender.Send(command, ct);
            return result.Match(
                onSuccess: id => Results.Created(
                    $"/api/v1/users/{id}",
                    new { userId = id, message = "Account created successfully." }),
                onError: err => Results.Problem(
                    detail: err,
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Registration Failed"));
        })
        .WithTags("Auth")
        .WithSummary("Register a new user account")
        .Produces(StatusCodes.Status201Created)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
        .AllowAnonymous();
    }
}
