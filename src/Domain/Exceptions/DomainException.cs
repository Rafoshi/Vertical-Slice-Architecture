using System.Net;

namespace AuthService.Domain.Exceptions;

/// <summary>
/// Base domain exception. All domain-level failures derive from this.
/// The API layer maps these to appropriate HTTP status codes via the GlobalExceptionHandler.
/// Note: exceptions are used for EXCEPTIONAL cases only (system errors, security violations).
/// Business validation failures (bad email format, wrong password) use Result<T,E>.
/// </summary>
public abstract class DomainException(string message, HttpStatusCode statusCode)
    : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

public sealed class UserAlreadyExistsException(string email)
    : DomainException($"A user with email '{email}' already exists.", HttpStatusCode.Conflict);

public sealed class InvalidCredentialsException()
    : DomainException("Invalid email or password.", HttpStatusCode.Unauthorized);

public sealed class InvalidTokenException(string reason = "Token is invalid or expired.")
    : DomainException(reason, HttpStatusCode.Unauthorized);

public sealed class UserNotFoundException(Guid userId)
    : DomainException($"User '{userId}' was not found.", HttpStatusCode.NotFound);
