using AuthService.Api.Middleware;
using AuthService.Application.UseCases.RegisterUser;
using MediatR;

namespace AuthService.Api;

/// <summary>
/// API layer DI registration.
/// Keeps Program.cs clean — all service registrations are co-located with the layer they belong to.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        // MediatR — discovers all IRequestHandler<,> in the assembly
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<RegisterUserHandler>());

        // Problem Details (RFC 9457) — standardized error response format
        services.AddProblemDetails();

        // Global exception handler — maps all unhandled exceptions to Problem Details
        services.AddExceptionHandler<GlobalExceptionHandler>();

        // OpenAPI / Scalar for interactive documentation
        services.AddOpenApi();

        return services;
    }
}
