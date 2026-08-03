using FluentValidation;
using MediatR;
using AuthService.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Common.Behaviors;

/// <summary>
/// MediatR Pipeline Behavior — runs FluentValidation BEFORE every handler.
/// 
/// WHY THIS IS BETTER THAN VALIDATING IN HANDLERS:
/// - Handlers stay focused on business logic, not input validation
/// - One place to add validation rules, one place to handle validation failures
/// - Zero boilerplate in handlers — validation is "free" via the pipeline
/// - Aligns with the "thin handler" ideal of VSA
/// 
/// The pipeline: Request → ValidationBehavior → LoggingBehavior → Handler → Response
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        if (!validators.Any())
            return await next();

        var context = new ValidationContext<TRequest>(request);
        var failures = validators
            .Select(v => v.Validate(context))
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (failures.Count is 0)
            return await next();

        // Aggregate all validation errors into one message
        var errors = string.Join("; ", failures.Select(f => f.ErrorMessage));
        throw new ValidationException(errors);
    }
}

/// <summary>
/// MediatR Pipeline Behavior — structured request logging.
/// Logs request name + duration AROUND every handler automatically.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        var requestName = typeof(TRequest).Name;
        logger.LogInformation("→ Handling {Request}", requestName);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var response = await next();
        sw.Stop();

        logger.LogInformation("← Handled {Request} in {Elapsed}ms", requestName, sw.ElapsedMilliseconds);
        return response;
    }
}
