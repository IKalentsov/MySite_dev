using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MySite.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class ProjectPublicOrderIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_projects_is_published",
                table: "projects");

            migrationBuilder.DropIndex(
                name: "ix_projects_sort_order",
                table: "projects");

            migrationBuilder.CreateIndex(
                name: "ix_projects_is_published_year_sort_order_id",
                table: "projects",
                columns: new[] { "is_published", "year", "sort_order", "id" },
                descending: new[] { false, true, false, false });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_projects_is_published_year_sort_order_id",
                table: "projects");

            migrationBuilder.CreateIndex(
                name: "ix_projects_is_published",
                table: "projects",
                column: "is_published");

            migrationBuilder.CreateIndex(
                name: "ix_projects_sort_order",
                table: "projects",
                column: "sort_order");
        }
    }
}
