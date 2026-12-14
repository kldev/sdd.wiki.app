using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214085656_PersonalAccessTokens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "personal_access_tokens",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                hint = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_personal_access_tokens", x => x.id);
                table.ForeignKey(
                    name: "fk_personal_access_tokens_user_id",
                    column: x => x.user_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "ix_personal_access_tokens_hash",
            schema: "wiki",
            table: "personal_access_tokens",
            column: "hash",
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "ix_personal_access_tokens_user_id",
            schema: "wiki",
            table: "personal_access_tokens",
            column: "user_id"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "personal_access_tokens", schema: "wiki");
    }
}
