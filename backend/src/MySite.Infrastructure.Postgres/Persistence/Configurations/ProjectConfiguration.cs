using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MySite.Domain.Content;

namespace MySite.Infrastructure.Postgres.Persistence.Configurations;

public class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("projects");
        builder.HasKey(project => project.Id);

        builder.Property(project => project.Link).HasMaxLength(500).IsRequired();

        // A link identifies a project to its visitors and is unique among stored projects. The
        // administration panel edits by the stable id, so changing the link keeps the same project
        // while a second project cannot take a link that is already stored.
        builder.HasIndex(project => project.Link).IsUnique().HasDatabaseName("ix_projects_link");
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