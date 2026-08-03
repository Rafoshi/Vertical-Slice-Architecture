using AuthService.Domain.Entities;
using AuthService.Domain.Ports;
using AuthService.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Persistence.Repositories;

/// <summary>
/// Secondary Adapter — implements the IUserRepository port using EF Core.
/// The Application layer never knows this exists; it only talks to the IUserRepository interface.
/// If we ever switch to Dapper or MongoDB, we create a new adapter class and swap the registration.
/// </summary>
public sealed class UserRepository(AuthDbContext db) : IUserRepository
{
    public Task<User?> FindByIdAsync(Guid id, CancellationToken ct = default)
        => db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> FindByEmailAsync(Email email, CancellationToken ct = default)
        => db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);

    public Task<bool> ExistsWithEmailAsync(Email email, CancellationToken ct = default)
        => db.Users.AnyAsync(u => u.Email == email, ct);

    public async Task AddAsync(User user, CancellationToken ct = default)
        => await db.Users.AddAsync(user, ct);

    public Task SaveChangesAsync(CancellationToken ct = default)
        => db.SaveChangesAsync(ct);
}
