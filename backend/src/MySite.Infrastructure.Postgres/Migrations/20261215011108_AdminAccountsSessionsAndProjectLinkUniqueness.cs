using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MySite.Infrastructure.Postgres.Migrations;

/// <inheritdoc />
public partial class AdminAccountsSessionsAndProjectLinkUniqueness : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "owner_accounts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                password_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                password_salt = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                password_iterations = table.Column<int>(type: "integer", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_owner_accounts", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "admin_sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                owner_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_admin_sessions", x => x.id);
                table.ForeignKey(
                    name: "fk_admin_sessions_owner_accounts_owner_account_id",
                    column: x => x.owner_account_id,
                    principalTable: "owner_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_projects_link",
            table: "projects",
            column: "link",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_admin_sessions_expires_at_utc",
            table: "admin_sessions",
            column: "expires_at_utc");

        migrationBuilder.CreateIndex(
            name: "ix_admin_sessions_owner_account_id",
            table: "admin_sessions",
            column: "owner_account_id");

        migrationBuilder.CreateIndex(
            name: "ix_admin_sessions_token_hash",
            table: "admin_sessions",
            column: "token_hash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "admin_sessions");

        migrationBuilder.DropTable(
            name: "owner_accounts");

        migrationBuilder.DropIndex(
            name: "ix_projects_link",
            table: "projects");
    }
}
