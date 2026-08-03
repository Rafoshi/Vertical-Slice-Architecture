using System.Net;
using AuthService.Common.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Common.Extensions;

/// <summary>
/// RFC 9457 Problem Details global exception handler.
/// Catches everything the pipeline behaviors and slices don't explicitly handle.
/// </summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext ctx, Exception exception, CancellationToken ct)
    {
        var (statusCode, title) = exception switch
        {
            AppException app => ((int)app.StatusCode, GetTitle(app.StatusCode)),
            ValidationException => (StatusCodes.Status400BadRequest, "Validation Failed"),
            OperationCanceledException => (StatusCodes.Status408RequestTimeout, "Request Timeout"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error")
        };

        logger.LogError(exception,
            "[{Type}] {Message} | TraceId: {TraceId}",
            exception.GetType().Name, exception.Message, ctx.TraceIdentifier);

        ctx.Response.StatusCode = statusCode;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = ctx,
            ProblemDetails =
            {
                Type = $"https://httpstatuses.com/{statusCode}",
                Title = title,
                Status = statusCode,
                Detail = exception.Message,
                Instance = ctx.Request.Path,
                Extensions = { ["traceId"] = ctx.TraceIdentifier }
            }
        });
    }

    private static string GetTitle(HttpStatusCode code) => code switch
    {
        HttpStatusCode.NotFound => "Not Found",
        HttpStatusCode.Conflict => "Conflict",
        HttpStatusCode.Unauthorized => "Unauthorized",
        HttpStatusCode.Forbidden => "Forbidden",
        _ => "An Error Occurred"
    };
}

/// <summary>
/// Central registration of all endpoints in the solution.
/// Each feature slice registers itself via IEndpointDefinition.
/// Program.cs calls app.MapAllEndpoints() — zero boilerplate per feature.
/// </summary>
public interface IEndpointDefinition
{
    void MapEndpoints(IEndpointRouteBuilder app);
}

public static class EndpointExtensions
{
    /// <summary>Auto-discovers and maps all IEndpointDefinition implementations.</summary>
    public static WebApplication MapAllEndpoints(this WebApplication app)
    {
        var definitions = app.Services.GetRequiredService<IEnumerable<IEndpointDefinition>>();
        foreach (var def in definitions)
            def.MapEndpoints(app);
        return app;
    }

    /// <summary>Registers all IEndpointDefinition implementations from the calling assembly.</summary>
    public static IServiceCollection AddEndpoints(this IServiceCollection services)
    {
        var assembly = System.Reflection.Assembly.GetCallingAssembly();
        var types = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                        && t.IsAssignableTo(typeof(IEndpointDefinition)));

        foreach (var type in types)
            services.AddSingleton(typeof(IEndpointDefinition), type);

        return services;
    }
}
