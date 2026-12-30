using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MySite.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261230114513_UnlimitedProjectLinks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_projects_link",
            table: "projects");

        migrationBuilder.AlterColumn<string>(
            name: "link",
            table: "projects",
            type: "text",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(500)",
            oldMaxLength: 500);

        migrationBuilder.AddColumn<byte[]>(
            name: "link_digest",
            table: "projects",
            type: "bytea",
            nullable: false,
            computedColumnSql: "sha256(replace(link, E'\\\\', E'\\\\\\\\')::bytea)",
            stored: true);

        migrationBuilder.CreateIndex(
            name: "ix_projects_link_digest",
            table: "projects",
            column: "link_digest",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_projects_link_digest",
            table: "projects");

        migrationBuilder.DropColumn(
            name: "link_digest",
            table: "projects");

        migrationBuilder.AlterColumn<string>(
            name: "link",
            table: "projects",
            type: "character varying(500)",
            maxLength: 500,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "text");

        migrationBuilder.CreateIndex(
            name: "ix_projects_link",
            table: "projects",
            column: "link",
            unique: true);
    }
}
