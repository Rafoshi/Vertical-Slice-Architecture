using AuthService.Api.Contracts;
using AuthService.Application.UseCases.LoginUser;
using AuthService.Application.UseCases.RefreshToken;
using AuthService.Application.UseCases.RegisterUser;
using AuthService.Application.UseCases.RevokeToken;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Api.Endpoints;

/// <summary>
/// Primary Adapter — maps HTTP requests to MediatR commands/queries.
/// This class knows about HTTP (status codes, routing, headers).
/// It does NOT know about EF Core, BCrypt, or JWT implementation details.
///
/// Minimal API endpoint groups: clean, performant, and AOT-friendly (vs Controllers).
/// </summary>
public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth")
            .WithTags("Authentication");

        group.MapPost("/register", RegisterAsync)
            .WithName("Register")
            .WithSummary("Register a new user account")
            .WithDescription("Creates a new user account with the provided email and password.")
            .Produces<RegisterResponse>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .AllowAnonymous();

        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .WithSummary("Authenticate and receive JWT tokens")
            .WithDescription("Returns an access token (15 min) and refresh token (7 days).")
            .Produces<TokenResponse>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status401Unauthorized)
            .AllowAnonymous();

        group.MapPost("/refresh", RefreshAsync)
            .WithName("RefreshToken")
            .WithSummary("Rotate refresh token and get a new token pair")
            .WithDescription("Uses the refresh token to issue a new access + refresh token pair. Old refresh token is invalidated.")
            .Produces<TokenResponse>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status401Unauthorized)
            .AllowAnonymous();

        group.MapDelete("/logout", LogoutAsync)
            .WithName("Logout")
            .WithSummary("Revoke a refresh token")
            .WithDescription("Invalidates the provided refresh token. Access token expires naturally.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .RequireAuthorization();

        return app;
    }

    private static async Task<IResult> RegisterAsync(
        [FromBody] RegisterRequest request,
        ISender sender,
        CancellationToken ct)
    {
        var result = await sender.Send(new RegisterUserCommand(request.Email, request.Password), ct);

        return result.Match(
            onSuccess: userId => Results.Created(
                $"/api/v1/users/{userId}",
                new RegisterResponse(userId, "Account created successfully.")),
            onError: error => Results.Problem(
                detail: error,
                statusCode: StatusCodes.Status400BadRequest,
                title: "Registration Failed"));
    }

    private static async Task<IResult> LoginAsync(
        [FromBody] LoginRequest request,
        ISender sender,
        CancellationToken ct)
    {
        var result = await sender.Send(new LoginUserCommand(request.Email, request.Password), ct);

        return result.Match(
            onSuccess: pair => Results.Ok(new TokenResponse(
                pair.AccessToken,
                pair.RefreshToken,
                pair.AccessTokenExpiresAt,
                pair.RefreshTokenExpiresAt)),
            onError: error => Results.Problem(
                detail: error,
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Authentication Failed"));
    }

    private static async Task<IResult> RefreshAsync(
        [FromBody] RefreshTokenRequest request,
        ISender sender,
        CancellationToken ct)
    {
        var result = await sender.Send(new RefreshTokenCommand(request.RefreshToken), ct);

        return result.Match(
            onSuccess: pair => Results.Ok(new TokenResponse(
                pair.AccessToken,
                pair.RefreshToken,
                pair.AccessTokenExpiresAt,
                pair.RefreshTokenExpiresAt)),
            onError: error => Results.Problem(
                detail: error,
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Token Refresh Failed"));
    }

    private static async Task<IResult> LogoutAsync(
        [FromBody] RevokeTokenRequest request,
        ISender sender,
        CancellationToken ct)
    {
        var result = await sender.Send(new RevokeTokenCommand(request.RefreshToken), ct);

        return result.Match(
            onSuccess: _ => Results.NoContent(),
            onError: error => Results.Problem(
                detail: error,
                statusCode: StatusCodes.Status400BadRequest,
                title: "Logout Failed"));
    }
}
