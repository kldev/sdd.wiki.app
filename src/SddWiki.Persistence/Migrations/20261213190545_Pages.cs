using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261213190545_Pages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "folders",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                space_id = table.Column<Guid>(type: "uuid", nullable: false),
                path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                path_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_folders", x => x.id);
                table.ForeignKey(
                    name: "fk_folders_space_id",
                    column: x => x.space_id,
                    principalSchema: "wiki",
                    principalTable: "spaces",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "pages",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                space_id = table.Column<Guid>(type: "uuid", nullable: false),
                path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                path_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                tags = table.Column<List<string>>(type: "text[]", nullable: false),
                current_version = table.Column<int>(type: "integer", nullable: false),
                size = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pages", x => x.id);
                table.ForeignKey(
                    name: "fk_pages_space_id",
                    column: x => x.space_id,
                    principalSchema: "wiki",
                    principalTable: "spaces",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
                table.ForeignKey(
                    name: "fk_pages_updated_by_id",
                    column: x => x.updated_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "page_links",
            schema: "wiki",
            columns: table => new
            {
                page_id = table.Column<Guid>(type: "uuid", nullable: false),
                target_space_key = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                target_path_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                target_path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_page_links", x => new
                {
                    x.page_id,
                    x.target_space_key,
                    x.target_path_key,
                });
                table.ForeignKey(
                    name: "fk_page_links_page_id",
                    column: x => x.page_id,
                    principalSchema: "wiki",
                    principalTable: "pages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "page_versions",
            schema: "wiki",
            columns: table => new
            {
                page_id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                content = table.Column<string>(type: "text", nullable: false),
                note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                author_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                origin = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                restored_from = table.Column<int>(type: "integer", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_page_versions", x => new { x.page_id, x.number });
                table.ForeignKey(
                    name: "fk_page_versions_author_id",
                    column: x => x.author_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_page_versions_page_id",
                    column: x => x.page_id,
                    principalSchema: "wiki",
                    principalTable: "pages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "ix_folders_space_id_path_key",
            schema: "wiki",
            table: "folders",
            columns: new[] { "space_id", "path_key" },
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "ix_page_links_target_space_key_target_path_key",
            schema: "wiki",
            table: "page_links",
            columns: new[] { "target_space_key", "target_path_key" }
        );

        migrationBuilder.CreateIndex(name: "ix_page_versions_author_id", schema: "wiki", table: "page_versions", column: "author_id");

        migrationBuilder.CreateIndex(
            name: "ix_pages_space_id_path_key",
            schema: "wiki",
            table: "pages",
            columns: new[] { "space_id", "path_key" },
            unique: true,
            filter: "deleted_at IS NULL"
        );

        migrationBuilder.CreateIndex(name: "ix_pages_updated_by_id", schema: "wiki", table: "pages", column: "updated_by_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "folders", schema: "wiki");

        migrationBuilder.DropTable(name: "page_links", schema: "wiki");

        migrationBuilder.DropTable(name: "page_versions", schema: "wiki");

        migrationBuilder.DropTable(name: "pages", schema: "wiki");
    }
}
