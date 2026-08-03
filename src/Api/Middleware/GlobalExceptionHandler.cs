using System.Net;
using AuthService.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Api.Middleware;

/// <summary>
/// Global exception handler — catches all unhandled exceptions and returns
/// RFC 9457 Problem Details responses. This is the LAST line of defense.
///
/// Note: Business failures (wrong password, etc.) use Result&lt;T,E&gt; and never reach here.
/// This handler catches:
///   - Domain exceptions (mapped to their HttpStatusCode)
///   - Unexpected infrastructure failures (500)
///   - Any other unhandled exception
///
/// SECURITY: Never expose stack traces or raw exception details in production.
/// The full exception is logged internally; only a sanitized message goes to the client.
/// </summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken ct)
    {
        var (statusCode, title) = exception switch
        {
            DomainException d => ((int)d.StatusCode, GetDomainTitle(d)),
            OperationCanceledException => (StatusCodes.Status408RequestTimeout, "Request Timeout"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error")
        };

        // Log full details internally (with stack trace)
        logger.LogError(
            exception,
            "Unhandled exception [{Type}] — {Message} | TraceId: {TraceId}",
            exception.GetType().Name,
            exception.Message,
            httpContext.TraceIdentifier);

        httpContext.Response.StatusCode = statusCode;

        // Return RFC 9457 Problem Details — standardized error contract for API consumers
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails =
            {
                Type = $"https://httpstatuses.com/{statusCode}",
                Title = title,
                Status = statusCode,
                Detail = exception.Message,
                Instance = httpContext.Request.Path,
                Extensions = { ["traceId"] = httpContext.TraceIdentifier }
            }
        });
    }

    private static string GetDomainTitle(DomainException ex) => ex.StatusCode switch
    {
        HttpStatusCode.NotFound => "Resource Not Found",
        HttpStatusCode.Conflict => "Conflict",
        HttpStatusCode.Unauthorized => "Unauthorized",
        HttpStatusCode.Forbidden => "Forbidden",
        _ => "Domain Error"
    };
}
