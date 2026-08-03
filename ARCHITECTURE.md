# Architecture Guide — Auth Microservice

> **For future developers joining this project.**
> This document explains every architectural decision made, the reasoning behind it,
> and the trade-offs you should be aware of before making changes.

---

## Table of Contents

1. [Architecture Choice: Ports & Adapters (Hexagonal)](#architecture-choice)
2. [Why NOT the alternatives?](#why-not-alternatives)
3. [Pros & Cons](#pros--cons)
4. [Complete File Structure](#complete-file-structure)
5. [The Dependency Rule](#the-dependency-rule)
6. [Key Patterns Used](#key-patterns-used)
7. [Adding a New Feature — Step by Step](#adding-a-new-feature)
8. [FAQ for New Devs](#faq)

---

## Architecture Choice

### Ports & Adapters (Hexagonal Architecture)

**Created by:** Alistair Cockburn (2005)
**Core idea:** Your application has a "hexagonal" shape with a pure business core in the center,
surrounded by ports (interfaces) through which the outside world communicates.

```
                    ┌─────────────────────────────────┐
                    │         OUTSIDE WORLD           │
                    │  (HTTP, DB, Email, JWT, BCrypt)  │
                    └──────────┬──────────────────────┘
                               │
          PRIMARY ADAPTERS     │     SECONDARY ADAPTERS
          (Driving side)       │     (Driven side)
                               │
    HTTP Request ──────────────┼──────────────── PostgreSQL
    Minimal API  ──────────────┼──────────────── BCrypt
    gRPC (future)──────────────┼──────────────── Mailer (future)
                               │
                    ┌──────────▼──────────────────────┐
                    │      APPLICATION CORE           │
                    │                                 │
                    │  ┌─────────────────────────┐   │
                    │  │        DOMAIN           │   │
                    │  │  User · RefreshToken    │   │
                    │  │  Email · HashedPassword │   │
                    │  │  Ports (interfaces)     │   │
                    │  └─────────────────────────┘   │
                    │                                 │
                    │  ┌─────────────────────────┐   │
                    │  │      APPLICATION        │   │
                    │  │  RegisterUser Use Case  │   │
                    │  │  LoginUser Use Case     │   │
                    │  │  RefreshToken Use Case  │   │
                    │  └─────────────────────────┘   │
                    └─────────────────────────────────┘
```

**The fundamental rule:** Dependencies always point INWARD.

- `Api` knows about `Application` and `Domain`
- `Infrastructure` knows about `Domain`
- `Application` knows about `Domain`
- **`Domain` knows about NOTHING** — zero external dependencies

---

## Why NOT the Alternatives?

### ❌ Traditional N-Layer (Controllers → Services → Repositories)

The classic approach most .NET devs learned:

```
[Controller] → [Service] → [Repository] → [Database]
```

**Why we rejected it:**
- Business logic leaks into Services that also handle validation, mapping, logging
- Services depend on `DbContext` directly — you cannot test without a database
- Adding a new feature touches every layer
- Replacing PostgreSQL with MongoDB requires changes in Services (not just Repos)

### ❌ Vertical Slice Architecture (VSA)

Feature-first organization where ALL code for a feature lives together:
`Features/RegisterUser/RegisterUserEndpoint+Handler+Validator+DbQuery.cs`

**Why we didn't choose pure VSA:**
- Great for large teams building many independent features fast
- BUT: for an authentication service, the domain rules (password strength, token rotation)
  should NOT be duplicated across slices
- A shared, rich domain model protects us from inconsistency between features
- Auth is security-critical — we want the compiler to enforce boundaries, not conventions

### ✅ Why Ports & Adapters wins for Auth:

| Concern | Ports & Adapters |
|---------|-----------------|
| Can I swap PostgreSQL for MongoDB? | Yes — write a new `IUserRepository` adapter |
| Can I test `RegisterUserHandler` without a DB? | Yes — mock `IUserRepository` |
| Can I add a gRPC interface? | Yes — add a gRPC primary adapter |
| Are auth rules scattered or centralized? | Centralized in Domain |
| Is it overkill for a small service? | Slightly, but justified for security-critical code |

---

## Pros & Cons

### ✅ Pros

**1. Testability**
Because the Application layer only depends on interfaces (ports), you can unit test
every use case handler with mocks — no database, no HTTP server needed.
```csharp
// Test RegisterUserHandler with a fake repository — runs in milliseconds
var handler = new RegisterUserHandler(new FakeUserRepository(), new BcryptPasswordHasher());
```

**2. Replaceability**
Every infrastructure concern is behind an interface. Want to:
- Switch BCrypt → Argon2? Write a new `IPasswordHasher`, swap the DI registration.
- Switch PostgreSQL → MongoDB? Write a new `IUserRepository` adapter.
- Switch HTTP → gRPC? Add a gRPC primary adapter. The use cases don't change.

**3. Domain Purity**
The `Domain` project has ZERO NuGet dependencies. It compiles in milliseconds and
can be understood by reading just the entities and port interfaces.
This is your *source of truth* for business rules.

**4. Security by Design**
Auth rules live in one place:
- Password validation → `RegisterUserHandler`
- Token rotation → `RefreshTokenHandler`
- Reuse detection → `RefreshTokenHandler`
- Anti-enumeration → `LoginUserHandler` (same error for wrong email OR wrong password)

**5. Compiler-enforced Boundaries**
The type system prevents mistakes:
- `HashedPassword` type: you cannot accidentally pass a plain-text string where a hash is expected
- `Email` type: you cannot skip validation — you must call `Email.Create()` which returns a `Result`
- `Result<T,E>`: you cannot ignore error cases — the compiler forces you to call `.Match()`

### ⚠️ Cons (be honest with yourself)

**1. More boilerplate for simple changes**
Adding a new field to `User` requires: domain entity change, EF configuration change,
use case handler update, API contract update. It's more files than N-Layer.

**2. Steeper learning curve**
Developers unfamiliar with hexagonal architecture, DDD, or railway-oriented programming
will need ~1-2 days to understand the flow before they can contribute effectively.

**3. Over-engineering risk**
For a tiny CRUD service with no business rules, this architecture is overkill.
It is justified here because:
- Authentication has complex, security-critical business rules
- Testability is non-negotiable for security code
- The service will grow (passkeys, OAuth, MFA)

**4. Interface proliferation**
Every secondary port has an interface + at least one implementation.
For very simple cases, this feels like unnecessary indirection.
The payoff comes when writing tests or swapping implementations.

---

## Complete File Structure

```
api/
│
├── Program.cs                              ← Composition Root (thin wiring only)
├── appsettings.json                        ← Base configuration
├── appsettings.Development.json            ← Dev overrides (verbose logging)
├── api.csproj                              ← Single project (all layers in one assembly)
├── Dockerfile                              ← Multi-stage build, non-root user
├── docker-compose.yml                      ← Postgres + API with health checks
│
└── src/
    │
    ├── Domain/                             ══════════════════════════════
    │   │                                   LAYER: DOMAIN
    │   │                                   • Zero external dependencies
    │   │                                   • Pure C# — no framework imports
    │   │                                   • Defines WHAT the app needs
    │   ├── Entities/
    │   │   ├── User.cs                     Aggregate root — factory method pattern
    │   │   └── RefreshToken.cs             Token entity with lifecycle methods
    │   │
    │   ├── ValueObjects/
    │   │   ├── Email.cs                    Self-validating, immutable record
    │   │   └── HashedPassword.cs           Strongly-typed wrapper (type safety)
    │   │
    │   ├── Exceptions/
    │   │   └── DomainException.cs          Exception hierarchy (for truly exceptional cases)
    │   │
    │   └── Ports/                          ← SECONDARY PORTS (outbound interfaces)
    │       ├── IUserRepository.cs          How we need to store users
    │       ├── IRefreshTokenRepository.cs  How we need to store tokens
    │       ├── IPasswordHasher.cs          How we need to hash passwords
    │       └── ITokenGenerator.cs          How we need to generate tokens
    │
    ├── Application/                        ══════════════════════════════
    │   │                                   LAYER: APPLICATION
    │   │                                   • Orchestrates domain + ports
    │   │                                   • One handler per use case (SRP)
    │   │                                   • No framework dependencies
    │   ├── Common/
    │   │   └── Result.cs                   Railway-oriented error handling monad
    │   │
    │   └── UseCases/
    │       ├── RegisterUser/
    │       │   ├── RegisterUserCommand.cs  Input DTO + IRequest marker (MediatR)
    │       │   └── RegisterUserHandler.cs  Validates → Creates → Persists
    │       │
    │       ├── LoginUser/
    │       │   ├── LoginUserCommand.cs     + TokenPair response DTO + JwtOptions
    │       │   └── LoginUserHandler.cs     Validates creds → Issues token pair
    │       │
    │       ├── RefreshToken/
    │       │   ├── RefreshTokenCommand.cs
    │       │   └── RefreshTokenHandler.cs  Rotation + reuse detection logic
    │       │
    │       └── RevokeToken/
    │           ├── RevokeTokenCommand.cs
    │           └── RevokeTokenHandler.cs   Logout — invalidates refresh token
    │
    ├── Infrastructure/                     ══════════════════════════════
    │   │                                   LAYER: INFRASTRUCTURE
    │   │                                   • Implements all secondary ports
    │   │                                   • Knows about EF Core, BCrypt, JWT
    │   │                                   • NEVER imported by Domain/Application
    │   ├── Persistence/
    │   │   ├── AuthDbContext.cs            EF Core context (sealed, config-based)
    │   │   ├── Configurations/
    │   │   │   ├── UserConfiguration.cs    Fluent API: columns, indexes, conversions
    │   │   │   └── RefreshTokenConfiguration.cs
    │   │   └── Repositories/
    │   │       ├── UserRepository.cs       ← Implements IUserRepository (EF Core)
    │   │       └── RefreshTokenRepository.cs ← Implements IRefreshTokenRepository
    │   │
    │   ├── Security/
    │   │   ├── BcryptPasswordHasher.cs     ← Implements IPasswordHasher (BCrypt)
    │   │   └── JwtTokenGenerator.cs        ← Implements ITokenGenerator (JWT)
    │   │
    │   └── DependencyInjection.cs          Wires ports → adapters + JWT Auth config
    │
    └── Api/                                ══════════════════════════════
        │                                   LAYER: API (Primary Adapters)
        │                                   • Knows about HTTP
        │                                   • Maps HTTP ↔ MediatR commands
        │                                   • Does NOT contain business logic
        ├── Endpoints/
        │   └── AuthEndpoints.cs            Minimal API groups (POST/DELETE /auth/*)
        │
        ├── Middleware/
        │   └── GlobalExceptionHandler.cs   RFC 9457 Problem Details error responses
        │
        ├── Contracts/
        │   └── AuthContracts.cs            HTTP Request/Response DTOs (wire format)
        │
        └── DependencyInjection.cs          MediatR + ProblemDetails + OpenAPI setup
```

---

## The Dependency Rule

This is the most important rule in the entire codebase. **NEVER violate it.**

```
✅ ALLOWED:
  Api         → Application  (e.g., sends MediatR commands)
  Api         → Domain       (e.g., uses domain entities in contracts)
  Application → Domain       (e.g., calls domain factory methods)
  Infrastructure → Domain    (e.g., implements IUserRepository)

❌ FORBIDDEN:
  Domain      → Application  (domain cannot know about use cases)
  Domain      → Infrastructure (domain cannot know EF Core exists)
  Application → Infrastructure (application cannot know BCrypt exists)
  Application → Api          (no circular dependencies)
```

**How to enforce this in the future:**
Add ArchUnitNET as a test dependency and write architectural unit tests:
```csharp
[Fact]
public void Domain_should_not_depend_on_Infrastructure()
{
    var result = Types.InAssembly(DomainAssembly)
        .ShouldNot().HaveDependencyOn("AuthService.Infrastructure")
        .GetResult();
    result.IsSuccessful.Should().BeTrue();
}
```

---

## Key Patterns Used

### 1. Result<T, E> — Railway-Oriented Programming

**Instead of:** throwing exceptions for expected failures (bad email, wrong password)
**We use:** `Result<T, E>` which forces the caller to handle both success and failure

```csharp
// The compiler FORCES you to handle both paths:
return result.Match(
    onSuccess: id   => Results.Created(...),
    onError:   err  => Results.Problem(...)
);
```

### 2. Value Objects — Type Safety

```csharp
// ❌ Without value objects — easy to mix up strings:
void CreateUser(string email, string passwordHash) { ... }
CreateUser(passwordHash, email); // BUG: args swapped, compiles fine

// ✅ With value objects — impossible to mix up:
void CreateUser(Email email, HashedPassword password) { ... }
CreateUser(password, email); // ✅ COMPILE ERROR
```

### 3. Factory Method Pattern

Entities are NEVER created with `new User()` from outside the Domain.
Instead, `User.Create(email, password)` is the single place where a valid User is born.
This guarantees invariants: Id is always a new GUID, CreatedAt is always UTC, etc.

### 4. MediatR (Mediator Pattern)

The API layer sends a Command to MediatR. MediatR finds the handler and calls it.
This decouples the HTTP endpoint from the use case handler — the endpoint does NOT
import the handler class directly. Adding a new behavior (logging, validation, caching)
is done via MediatR pipeline behaviors without touching any handler.

### 5. Refresh Token Rotation + Reuse Detection

```
First login:     Token A issued, stored in DB
Refresh (legit): Token A → Token B (A marked replaced, B issued)
Replay attack:   Token A replayed → A is already revoked → ALL tokens for user revoked
                 User must log in again (attacker loses access)
```

---

## Adding a New Feature

Example: Add "Change Password" endpoint.

**Step 1 — Domain Port** (if new persistence is needed)
Add `UpdatePasswordAsync(User user)` to `IUserRepository` if needed, or use existing.

**Step 2 — Application Use Case**
```
src/Application/UseCases/ChangePassword/
  ├── ChangePasswordCommand.cs   (email, old password, new password)
  └── ChangePasswordHandler.cs  (verify old → hash new → update user → save)
```

**Step 3 — Infrastructure** (only if new port was added)
Implement the new method in `UserRepository.cs`.

**Step 4 — API Contract**
Add `ChangePasswordRequest` to `AuthContracts.cs`.

**Step 5 — Endpoint**
Add `group.MapPut("/change-password", ChangePasswordAsync)` to `AuthEndpoints.cs`.

That's it. Existing handlers and domain logic are untouched.

---

## FAQ

**Q: Why not use ASP.NET Core Identity?**
A: Identity is a framework, not a library. It imposes its own User model, tables, and DI setup.
By building our own thin auth layer, we have full control over the domain model and can
understand every line of code. In production, you'd evaluate OpenIddict on top of this foundation.

**Q: Why EF Core instead of Dapper?**
A: EF Core gives us migrations, change tracking, and value object conversions with minimal boilerplate.
The `IUserRepository` interface means we can replace it with Dapper in ~1 hour if needed.

**Q: Why are all layers in one .csproj instead of separate projects?**
A: For simplicity and developer experience in a single-service context.
The dependency rule is enforced by conventions and (optionally) ArchUnitNET tests.
In a multi-team monorepo, you'd split into separate projects for compiler-enforced isolation.

**Q: Why Minimal APIs instead of Controllers?**
A: Minimal APIs are faster (less middleware overhead), AOT-compatible, and more explicit.
Controllers add magic (model binding, filters) that Minimal APIs make explicit.
They also compose better with endpoint groups in .NET 10.

**Q: What is the recommended way to run migrations?**
A: Install the EF Core tools: `dotnet tool install -g dotnet-ef`
Then: `dotnet ef migrations add <MigrationName>` and `dotnet ef database update`.
In production, run migrations as part of the deployment pipeline, not on app startup.
