using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MySite.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class AdminSessionUpdatedAtAndProfileSingleton : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "singleton_key",
            table: "owner_profiles",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<DateTime>(
            name: "updated_at_utc",
            table: "admin_sessions",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.CreateIndex(
            name: "ux_owner_profiles_singleton",
            table: "owner_profiles",
            column: "singleton_key",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_owner_profiles_singleton",
            table: "owner_profiles");

        migrationBuilder.DropColumn(
            name: "singleton_key",
            table: "owner_profiles");

        migrationBuilder.DropColumn(
            name: "updated_at_utc",
            table: "admin_sessions");
    }
}
