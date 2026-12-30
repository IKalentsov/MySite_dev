using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MySite.Domain.Content;

namespace MySite.Infrastructure.Postgres.Persistence.Configurations;

public class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    internal const string LinkIndex = "ix_projects_link_digest";

    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("projects");
        builder.HasKey(project => project.Id);

        builder.Property(project => project.Link).IsRequired();

        // A full URL can exceed the B-tree key limit. Escape literal backslashes before the
        // bytea cast so PostgreSQL hashes the original bytes, including any escape-like text.
        builder.Property<byte[]>("LinkDigest")
            .HasComputedColumnSql("""sha256(replace(link, E'\\', E'\\\\')::bytea)""", stored: true)
            .IsRequired();
        builder.HasIndex("LinkDigest").IsUnique().HasDatabaseName(LinkIndex);
        builder.Property(project => project.Year).IsRequired();
        builder.Property(project => project.SortOrder).IsRequired();
        builder.Property(project => project.IsPublished).IsRequired();
        builder.Property(project => project.CreatedAtUtc).IsRequired();
        builder.Property(project => project.UpdatedAtUtc).IsRequired();

        builder
            .HasMany(project => project.Translations)
            .WithOne()
            .HasForeignKey(translation => translation.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(project => project.Stack)
            .WithOne()
            .HasForeignKey(item => item.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        // The public project query filters on the published flag and then orders by year descending,
        // sort order ascending and id ascending. One composite index serves both the filter and the
        // whole ORDER BY, so the single-column indexes it replaces would only add write cost.
        builder
            .HasIndex(project => new { project.IsPublished, project.Year, project.SortOrder, project.Id })
            .IsDescending(false, true, false, false);

        // The admin list sorts the whole table by year descending, sort order ascending and id
        // ascending without the publication filter, so this order needs its own index.
        builder
            .HasIndex(project => new { project.Year, project.SortOrder, project.Id })
            .IsDescending(true, false, false);
    }
}
