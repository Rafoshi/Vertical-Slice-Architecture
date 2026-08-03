using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Domain.Ports;

/// <summary>
/// Secondary Port — defines how the Application layer needs to interact with user storage.
/// The Domain defines WHAT it needs; the Infrastructure decides HOW to store it.
/// This interface lives in Domain so the Application can depend on it without knowing EF Core exists.
/// </summary>
public interface IUserRepository
{
    Task<User?> FindByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> FindByEmailAsync(Email email, CancellationToken ct = default);
    Task<bool> ExistsWithEmailAsync(Email email, CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
