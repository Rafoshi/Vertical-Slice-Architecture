# Architecture Guide — Auth Microservice (VSA + MediatR + .NET Aspire)

> **For future developers joining this project.**
> This is the 2026 standard for .NET microservices: feature-first, thin handlers, observable by default.

---

## Architecture Choice: Vertical Slice Architecture (VSA)

VSA organizes code by **business feature**, not by technical layer.
Every file a developer needs to understand or change a feature lives in **one folder**.

```
┌─────────────────────────────────────────────────────────────────────┐
│                    FEATURE SLICE (one folder)                       │
│                                                                     │
│  Register.cs                                                        │
│  ├── RegisterCommand    — "what data comes in"                      │
│  ├── RegisterValidator  — "is the data valid?" (FluentValidation)   │
│  ├── RegisterHandler    — "what does the feature do?" (MediatR)     │
│  └── RegisterEndpoint   — "how does HTTP reach it?" (Minimal API)   │
└─────────────────────────────────────────────────────────────────────┘
```

---

## Why VSA over Hexagonal (Ports & Adapters)?

| Concern | Hexagonal | VSA |
|---------|-----------|-----|
| **Find all code for a feature** | Jump across 5 folders | Open 1 file |
| **Add a new field** | Change 5 files across layers | Change 1-2 files |
| **Interfaces required?** | Yes — IUserRepository, ITokenGenerator, etc. | No — inject DbContext directly |
| **Test without a DB?** | Fast — mock the ports | Use Testcontainers (real DB, fast) |
| **Cognitive overhead** | High — must know the "layer" every class belongs to | Low — follow the feature |
| **Boilerplate** | High | Minimal |
| **Best for** | Complex, multi-team enterprise apps | Microservices, high-velocity teams |

### The key tradeoff

Hexagonal forces you to think in **layers**: "Where does this go? Domain? Application? Infrastructure?"
VSA forces you to think in **features**: "Which slice does this belong to?"

For a focused authentication microservice, features are the right unit of organization.

---

## Solution Structure

```
/home/ioshi/www/csharp/
│
├── AuthSystem.slnx                  ← Solution file
│
├── AppHost/                         ══ .NET Aspire Orchestrator ══
│   └── Program.cs                   Declares: Postgres + Auth API + wiring
│                                    Run this → dashboard + all services start
│
├── ServiceDefaults/                 ══ Shared Observability ══
│   └── ServiceDefaultsExtensions.cs OpenTelemetry + health checks + resilience
│                                    All services call builder.AddServiceDefaults()
│
└── api/                             ══ Auth Microservice ══
    ├── Program.cs                   Composition root (clean, ~80 lines)
    ├── appsettings.json
    ├── docker-compose.yml           Standalone mode (without Aspire)
    ├── Dockerfile
    │
    └── src/
        │
        ├── Features/                ══ THE CORE: Feature Slices ══
        │   └── Auth/
        │       ├── Register/
        │       │   └── Register.cs  Command + Validator + Handler + Endpoint
        │       ├── Login/
        │       │   └── Login.cs     Command + Validator + Handler + Endpoint
        │       ├── Refresh/
        │       │   └── Refresh.cs   Command + Validator + Handler + Endpoint
        │       └── Logout/
        │           └── Logout.cs    Command + Validator + Handler + Endpoint
        │
        ├── Common/                  ══ Shared cross-cutting code ══
        │   ├── SharedKernel.cs      Result<T,E> + Email VO + HashedPassword VO
        │   ├── Behaviors/
        │   │   └── PipelineBehaviors.cs  ValidationBehavior + LoggingBehavior
        │   ├── Exceptions/
        │   │   └── AppExceptions.cs      Exception hierarchy
        │   └── Extensions/
        │       └── WebAppExtensions.cs   GlobalExceptionHandler + IEndpointDefinition
        │
        ├── Domain/                  ══ Shared data models ══
        │   └── Entities/
        │       ├── User.cs          Aggregate (factory method, private setters)
        │       └── RefreshToken.cs  Token entity (rotate/revoke/detect reuse)
        │
        └── Infrastructure/          ══ Technical concerns ══
            ├── Persistence/
            │   ├── AuthDbContext.cs          EF Core context (injected into handlers)
            │   ├── Configurations/           EF Fluent API configs
            │   └── Migrations/               EF migrations
            └── Security/
                └── SecurityServices.cs       JwtGenerator + PasswordHasher + JwtOptions
```

---

## The MediatR Pipeline

Every feature request flows through this pipeline automatically.
Adding a new cross-cutting concern (caching, audit logging) = add one `IPipelineBehavior`.

```
HTTP Request
    │
    ▼
Minimal API Endpoint (maps HTTP → MediatR Command)
    │
    ▼ sender.Send(command)
    │
MediatR Pipeline:
    ├── LoggingBehavior     ← logs "→ Handling RegisterCommand" + elapsed time
    ├── ValidationBehavior  ← runs FluentValidation, throws if invalid
    └── Handler             ← pure business logic (direct DbContext access)
    │
    ▼
Result<T, E>
    │
    ▼
Endpoint maps Result → HTTP Response (201, 400, 401, etc.)
```

---

## .NET Aspire Integration

Aspire is the **orchestration layer** — it replaces docker-compose for development.

```
Run: dotnet run --project AppHost

Aspire automatically:
  ✅ Starts PostgreSQL container
  ✅ Starts pgAdmin (database GUI)
  ✅ Starts Auth API
  ✅ Injects connection strings via service discovery (no hardcoding)
  ✅ Opens dashboard at http://localhost:15888 with:
     - Live logs from all services
     - Distributed traces (follow a request across services)
     - Metrics (request rate, error rate, DB query times)
     - Health checks
```

**Without Aspire (standalone):** `docker compose up --build` in `api/`

---

## How to Add a New Feature

Example: `ChangePassword`

**Create one file:** `src/Features/Auth/ChangePassword/ChangePassword.cs`

```csharp
public static class ChangePassword
{
    // 1. Command
    public record Command(string CurrentPassword, string NewPassword) : IRequest<Result<bool, string>>;

    // 2. Validator
    public class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.NewPassword).MinimumLength(8).Matches("[A-Z]").Matches("[0-9]");
        }
    }

    // 3. Handler
    public class Handler(AuthDbContext db, PasswordHasher hasher, IHttpContextAccessor http)
        : IRequestHandler<Command, Result<bool, string>>
    {
        public async Task<Result<bool, string>> Handle(Command cmd, CancellationToken ct)
        {
            var userId = Guid.Parse(http.HttpContext!.User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
            var user = await db.Users.FindAsync([userId], ct);
            if (!hasher.Verify(cmd.CurrentPassword, user!.Password)) return "Current password is incorrect.";
            user.UpdatePassword(hasher.Hash(cmd.NewPassword));
            await db.SaveChangesAsync(ct);
            return true;
        }
    }

    // 4. Endpoint
    public class Endpoint : IEndpointDefinition
    {
        public void MapEndpoints(IEndpointRouteBuilder app)
        {
            app.MapPost("/api/v1/auth/change-password", async (Command cmd, ISender s, CancellationToken ct) =>
            {
                var r = await s.Send(cmd, ct);
                return r.Match(_ => Results.NoContent(), err => Results.Problem(detail: err, statusCode: 400));
            }).RequireAuthorization();
        }
    }
}
```

That's it. **Zero changes to existing files.** The `IEndpointDefinition` auto-registration picks it up automatically.

---

## Pros & Cons

### ✅ Pros of VSA + MediatR + Aspire

**1. Extreme locality**
Everything for a feature is in one file. No folder-hopping. A new dev can understand `Register.cs` in 5 minutes.

**2. Zero boilerplate interfaces**
No `IUserRepository`, no `ITokenGenerator`. DbContext is injected directly. If you need to swap databases, change one place.

**3. Pipeline behaviors = free cross-cutting concerns**
Validation, logging, caching — add a `IPipelineBehavior<,>` and it runs on EVERY handler, zero handler code changes.

**4. Aspire replaces docker-compose AND config hell**
No hardcoded connection strings. Service discovery injects everything. The dashboard replaces Kibana/Grafana for local dev.

**5. Independent deployability**
Each feature slice is self-contained. Two devs can work on `Login` and `Refresh` with zero merge conflicts.

**6. Auto-registration**
`builder.Services.AddEndpoints()` scans the assembly. `builder.Services.AddValidatorsFromAssembly(...)` scans for validators. `AddMediatR(...)` scans for handlers. Adding a feature = add a file, nothing else.

### ⚠️ Cons

**1. DbContext in handlers = no repository abstraction**
Unit testing handlers requires a real database (use Testcontainers) or an EF Core in-memory provider.
In Hexagonal, you could mock `IUserRepository` with a fake.

**2. Shared logic can become murky**
When two slices need the same behavior (e.g., "find user or throw"), there's no prescribed place.
Convention: extract to a `Common/` or `Queries/` static helper — but it requires discipline.

**3. "God slice" risk**
A feature slice can grow large if a handler has complex business logic.
Convention: keep handlers under ~50 lines. Extract domain logic to domain entities.

**4. Aspire is dev-only (for now)**
Aspire's AppHost orchestrates development. In production, you still need Kubernetes/ECS/Azure Container Apps.
Aspire generates deployment manifests but doesn't manage prod deployments yet.

---

## FAQ

**Q: Why no IUserRepository like before?**
In VSA, the handler IS the "repository" for its slice. `db.Users.AnyAsync(...)` IS your repository call.
The abstraction doesn't add value when the feature is the unit of isolation.

**Q: How do we test handlers without a repository mock?**
Use `Testcontainers.PostgreSQL` — spins up a real Postgres in a Docker container per test, tears it down after.
This is the modern approach: test against real infrastructure, not mocks.

**Q: Can we combine VSA with some domain richness?**
Yes. Domain entities (`User`, `RefreshToken`) still have private setters, factory methods, and behavior methods.
The domain is "thin" because auth business rules are simple. Richer domains would have more entity behavior.

**Q: Why not ControllerBase?**
Minimal APIs are faster (less reflection overhead), AOT-compatible, and more explicit.
Each endpoint declares exactly what it produces — no magic attributes.
