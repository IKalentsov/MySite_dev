using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MySite.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class AdminProjectListOrderIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "ix_projects_year_sort_order_id",
            table: "projects",
            columns: new[] { "year", "sort_order", "id" },
            descending: new[] { true, false, false });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_projects_year_sort_order_id",
            table: "projects");
    }
}
