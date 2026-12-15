using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MySite.Domain.Identity;

namespace MySite.Infrastructure.Postgres.Persistence.Configurations;

/// <summary>
/// One owner sign-in: an opaque token's hash, an absolute expiry and the account it belongs to.
/// Only the hash is stored, so the database never holds a usable bearer token.
/// </summary>
public class AdminSessionConfiguration : IEntityTypeConfiguration<AdminSession>
{
    public void Configure(EntityTypeBuilder<AdminSession> builder)
    {
        builder.ToTable("admin_sessions");
        builder.HasKey(session => session.Id);

        builder.Property(session => session.TokenHash).HasMaxLength(64).IsRequired();
        builder.Property(session => session.CreatedAtUtc).IsRequired();
        builder.Property(session => session.UpdatedAtUtc).IsRequired().HasDefaultValueSql("now()");
        builder.Property(session => session.ExpiresAtUtc).IsRequired();

        builder.HasIndex(session => session.TokenHash).IsUnique();
        builder.HasIndex(session => session.OwnerAccountId);
        builder.HasIndex(session => session.ExpiresAtUtc);

        builder
            .HasOne<OwnerAccount>()
            .WithMany()
            .HasForeignKey(session => session.OwnerAccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
