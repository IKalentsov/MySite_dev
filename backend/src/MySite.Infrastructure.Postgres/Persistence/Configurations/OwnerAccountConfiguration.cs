using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MySite.Domain.Identity;

namespace MySite.Infrastructure.Postgres.Persistence.Configurations;

/// <summary>
/// The single owner account. Only the salted password KDF result, its salt and the iteration
/// count are stored; there is no default row and no registration path.
/// </summary>
public class OwnerAccountConfiguration : IEntityTypeConfiguration<OwnerAccount>
{
    public void Configure(EntityTypeBuilder<OwnerAccount> builder)
    {
        builder.ToTable("owner_accounts");
        builder.HasKey(account => account.Id);

        builder.Property(account => account.PasswordHash).HasMaxLength(128).IsRequired();
        builder.Property(account => account.PasswordSalt).HasMaxLength(64).IsRequired();
        builder.Property(account => account.PasswordIterations).IsRequired();
        builder.Property(account => account.CreatedAtUtc).IsRequired();
        builder.Property(account => account.UpdatedAtUtc).IsRequired();
    }
}
