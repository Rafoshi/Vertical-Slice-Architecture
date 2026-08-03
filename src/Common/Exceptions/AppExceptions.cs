using System.Net;

namespace AuthService.Common.Exceptions;

/// <summary>
/// Exception hierarchy for domain-level failures that bubble up to the global handler.
/// In VSA, exceptions are used only for truly exceptional/unrecoverable cases.
/// Expected failures (wrong password, duplicate email) use Result&lt;T,E&gt; instead.
/// </summary>
public abstract class AppException(string message, HttpStatusCode statusCode) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

public sealed class UserAlreadyExistsException(string email)
    : AppException($"Email '{email}' is already registered.", HttpStatusCode.Conflict);

public sealed class InvalidCredentialsException()
    : AppException("Invalid credentials.", HttpStatusCode.Unauthorized);

public sealed class InvalidTokenException(string reason = "Token is invalid or expired.")
    : AppException(reason, HttpStatusCode.Unauthorized);

public sealed class UserNotFoundException(Guid id)
    : AppException($"User '{id}' was not found.", HttpStatusCode.NotFound);
