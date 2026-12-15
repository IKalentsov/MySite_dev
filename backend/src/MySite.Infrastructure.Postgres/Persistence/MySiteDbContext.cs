using Microsoft.EntityFrameworkCore;
using MySite.Domain.Content;
using MySite.Domain.Identity;

namespace MySite.Infrastructure.Postgres.Persistence;

public class MySiteDbContext : DbContext
{
    public MySiteDbContext(DbContextOptions<MySiteDbContext> options)
    : base(options)
    {

    }

    public DbSet<OwnerProfile> OwnerProfiles { get; set; }

    public DbSet<Project> Projects { get; set; }

    public DbSet<OwnerAccount> OwnerAccounts { get; set; }

    public DbSet<AdminSession> AdminSessions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Every IEntityTypeConfiguration in this assembly is picked up. Without this the
        // configurations exist but nothing applies them.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MySiteDbContext).Assembly);
    }
}