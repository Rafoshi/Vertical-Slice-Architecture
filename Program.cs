using System.Text;
using AuthService.Common.Behaviors;
using AuthService.Common.Extensions;
using AuthService.Features.Auth.Register;
using AuthService.Infrastructure.Persistence;
using AuthService.Infrastructure.Security;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using Serilog;

// ─────────────────────────────────────────────────────────────────────────────
// COMPOSITION ROOT — VSA + Aspire edition
// Dramatically simpler than the Hexagonal version:
// - No port/adapter registrations
// - No layer-by-layer DI setup
// - Features are self-registering via IEndpointDefinition
// ─────────────────────────────────────────────────────────────────────────────

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // ── Aspire Service Defaults (OTel + health checks + service discovery) ────
    builder.AddServiceDefaults();

    // ── Structured Logging via Serilog ────────────────────────────────────────
    builder.Host.UseSerilog((ctx, svc, cfg) =>
        cfg.ReadFrom.Configuration(ctx.Configuration)
           .ReadFrom.Services(svc)
           .Enrich.FromLogContext()
           .WriteTo.Console(outputTemplate:
               "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} — {Message:lj}{NewLine}{Exception}"));

    // ── Database (EF Core + PostgreSQL) ──────────────────────────────────────
    // When run via Aspire AppHost, "auth-db" is resolved via service discovery.
    // When run standalone, "DefaultConnection" from appsettings is used.
    var connectionString = builder.Configuration.GetConnectionString("auth-db")
        ?? builder.Configuration.GetConnectionString("DefaultConnection");

    builder.Services.AddDbContext<AuthDbContext>(opts =>
        opts.UseNpgsql(connectionString,
            npgsql => npgsql.EnableRetryOnFailure(maxRetryCount: 3)));

    // ── JWT Options (strongly typed) ──────────────────────────────────────────
    builder.Services.AddOptions<JwtOptions>()
        .BindConfiguration(JwtOptions.SectionName)
        .ValidateDataAnnotations()
        .ValidateOnStart();

    var jwtSettings = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()!;

    // ── Authentication & Authorization ────────────────────────────────────────
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(o =>
        {
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidAudience = jwtSettings.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(jwtSettings.Secret)),
                ClockSkew = TimeSpan.Zero
            };
        });
    builder.Services.AddAuthorization();

    // ── Security Services (concrete, no interfaces needed in VSA) ────────────
    builder.Services.AddScoped<JwtGenerator>();
    builder.Services.AddScoped<PasswordHasher>();

    // ── MediatR + Pipeline Behaviors ─────────────────────────────────────────
    // MediatR discovers all handlers in this assembly automatically.
    // Behaviors run in order: Logging → Validation → Handler
    builder.Services.AddMediatR(cfg =>
    {
        cfg.RegisterServicesFromAssemblyContaining<RegisterHandler>();
        cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
    });

    // ── FluentValidation (auto-discovers all validators in assembly) ──────────
    builder.Services.AddValidatorsFromAssemblyContaining<RegisterValidator>();

    // ── API Services ──────────────────────────────────────────────────────────
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddOpenApi();

    // ── Auto-register all IEndpointDefinition implementations ────────────────
    builder.Services.AddEndpoints();

    // ─────────────────────────────────────────────────────────────────────────
    var app = builder.Build();

    // ── Auto-run EF migrations on startup (dev convenience) ──────────────────
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        await db.Database.MigrateAsync();
    }

    // ── Middleware Pipeline ───────────────────────────────────────────────────
    app.UseExceptionHandler();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.MapScalarApiReference(o =>
        {
            o.Title = "Auth Microservice";
            o.Theme = ScalarTheme.DeepSpace;
        });
    }

    app.UseSerilogRequestLogging(o =>
        o.MessageTemplate = "HTTP {RequestMethod} {RequestPath} → {StatusCode} in {Elapsed:0.0}ms");

    app.UseAuthentication();
    app.UseAuthorization();

    // ── Map all feature endpoints + Aspire health endpoints ──────────────────
    app.MapAllEndpoints();      // Auto-discovers all IEndpointDefinition
    app.MapDefaultEndpoints();  // Aspire health check endpoints

    Log.Information("Auth Microservice (VSA + Aspire) starting...");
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
