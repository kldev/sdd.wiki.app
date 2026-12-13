using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261213181429_Accounts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "wiki");

        migrationBuilder.CreateTable(
            name: "users",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                login = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                full_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                auth_source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                password_hash = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                password_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                must_change_password = table.Column<bool>(type: "boolean", nullable: false),
                temporary_password_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                failed_attempts = table.Column<int>(type: "integer", nullable: false),
                locked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_sign_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_users", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "sessions",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                persistent = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                device = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sessions", x => x.id);
                table.ForeignKey(
                    name: "fk_sessions_user_id",
                    column: x => x.user_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
            }
        );

        migrationBuilder.CreateIndex(name: "ix_sessions_user_id", schema: "wiki", table: "sessions", column: "user_id");

        migrationBuilder.CreateIndex(name: "ix_users_login", schema: "wiki", table: "users", column: "login", unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_users_single_owner",
            schema: "wiki",
            table: "users",
            column: "role",
            unique: true,
            filter: "role = 'Owner'"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "sessions", schema: "wiki");

        migrationBuilder.DropTable(name: "users", schema: "wiki");
    }
}
