using AuthService.Api;
using AuthService.Api.Endpoints;
using AuthService.Infrastructure;
using AuthService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;

// ─────────────────────────────────────────────────────────────────────────────
// COMPOSITION ROOT
// This is the only place where all layers meet. It wires everything together.
// The rest of the codebase has zero knowledge of the other layers (by design).
// ─────────────────────────────────────────────────────────────────────────────

// Configure Serilog early so startup errors are captured
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // ── Logging ──────────────────────────────────────────────────────────────
    builder.Host.UseSerilog((ctx, services, cfg) =>
        cfg.ReadFrom.Configuration(ctx.Configuration)
           .ReadFrom.Services(services)
           .Enrich.FromLogContext()
           .WriteTo.Console(outputTemplate:
               "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} — {Message:lj}{NewLine}{Exception}"));

    // ── Layer registrations ───────────────────────────────────────────────────
    builder.Services
        .AddInfrastructure(builder.Configuration)  // EF Core + Repos + Security + JWT Auth
        .AddApiServices();                          // MediatR + ProblemDetails + OpenAPI

    // ─────────────────────────────────────────────────────────────────────────
    var app = builder.Build();

    // ── Auto-run EF Core migrations on startup (dev/demo convenience) ─────────
    // In production: use a dedicated migration runner or deployment script instead
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        await db.Database.MigrateAsync();
        Log.Information("Database migrations applied successfully.");
    }

    // ── Middleware pipeline ───────────────────────────────────────────────────
    // ORDER MATTERS: Exception handler must be first to catch errors from all subsequent middleware
    app.UseExceptionHandler();

    if (app.Environment.IsDevelopment())
    {
        // OpenAPI JSON spec
        app.MapOpenApi();
        // Scalar — beautiful interactive API docs at /scalar
        app.MapScalarApiReference(options =>
        {
            options.Title = "Auth Microservice API";
            options.Theme = ScalarTheme.DeepSpace;
            options.WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
        });
    }

    app.UseSerilogRequestLogging(options =>
    {
        options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} → {StatusCode} in {Elapsed:0.0}ms";
    });

    app.UseAuthentication();
    app.UseAuthorization();

    // ── Route mapping ─────────────────────────────────────────────────────────
    app.MapAuthEndpoints();

    // Health check endpoint
    app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow }))
        .WithTags("Health")
        .AllowAnonymous();

    Log.Information("Auth Microservice starting up...");
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly.");
}
finally
{
    await Log.CloseAndFlushAsync();
}
