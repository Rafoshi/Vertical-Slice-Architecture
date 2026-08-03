using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuthService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Fluent API configuration for the User entity.
/// Kept in a separate class (not inline in DbContext) for readability and SRP.
/// Value Objects (Email, HashedPassword) are mapped as owned types / value conversions.
/// </summary>
public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id)
            .HasColumnName("id")
            .ValueGeneratedNever(); // We generate GUIDs in the domain, not the DB

        // Map the Email value object: stored as a single TEXT column
        builder.Property(u => u.Email)
            .HasColumnName("email")
            .HasMaxLength(254)
            .IsRequired()
            .HasConversion(
                email => email.Value,
                raw => Email.Create(raw).Value!); // Reconstruction from DB

        builder.HasIndex(u => u.Email)
            .IsUnique()
            .HasDatabaseName("ix_users_email");

        // Map the HashedPassword value object
        builder.Property(u => u.Password)
            .HasColumnName("password_hash")
            .HasMaxLength(128)
            .IsRequired()
            .HasConversion(
                p => p.Value,
                raw => new HashedPassword(raw));

        builder.Property(u => u.Role)
            .HasColumnName("role")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(u => u.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(u => u.UpdatedAt)
            .HasColumnName("updated_at");

        // Navigation to refresh tokens (EF Core handles the backing field automatically)
        builder.HasMany(u => u.RefreshTokens)
            .WithOne(t => t.User)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
