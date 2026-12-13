using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261213185650_Spaces : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "spaces",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                key = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                visibility = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_spaces", x => x.id);
                table.CheckConstraint("ck_spaces_key", "key ~ '^[A-Z0-9]{2,6}$'");
                table.ForeignKey(
                    name: "fk_spaces_created_by_id",
                    column: x => x.created_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "space_members",
            schema: "wiki",
            columns: table => new
            {
                space_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                added_by_id = table.Column<Guid>(type: "uuid", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_space_members", x => new { x.space_id, x.user_id });
                table.ForeignKey(
                    name: "fk_space_members_added_by_id",
                    column: x => x.added_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_space_members_space_id",
                    column: x => x.space_id,
                    principalSchema: "wiki",
                    principalTable: "spaces",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
                table.ForeignKey(
                    name: "fk_space_members_user_id",
                    column: x => x.user_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
            }
        );

        migrationBuilder.CreateIndex(name: "ix_space_members_added_by_id", schema: "wiki", table: "space_members", column: "added_by_id");

        migrationBuilder.CreateIndex(name: "ix_space_members_user_id", schema: "wiki", table: "space_members", column: "user_id");

        migrationBuilder.CreateIndex(name: "ix_spaces_created_by_id", schema: "wiki", table: "spaces", column: "created_by_id");

        migrationBuilder.CreateIndex(name: "ix_spaces_key", schema: "wiki", table: "spaces", column: "key", unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "space_members", schema: "wiki");

        migrationBuilder.DropTable(name: "spaces", schema: "wiki");
    }
}
