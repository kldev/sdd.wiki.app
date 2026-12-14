using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214113501_PageComments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "page_comments",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                page_id = table.Column<Guid>(type: "uuid", nullable: false),
                thread_id = table.Column<Guid>(type: "uuid", nullable: true),
                author_id = table.Column<Guid>(type: "uuid", nullable: false),
                body = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                edited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                resolved_by_id = table.Column<Guid>(type: "uuid", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_page_comments", x => x.id);
                table.ForeignKey(
                    name: "fk_page_comments_author_id",
                    column: x => x.author_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_page_comments_page_id",
                    column: x => x.page_id,
                    principalSchema: "wiki",
                    principalTable: "pages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
                table.ForeignKey(
                    name: "fk_page_comments_resolved_by_id",
                    column: x => x.resolved_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull
                );
                table.ForeignKey(
                    name: "fk_page_comments_thread_id",
                    column: x => x.thread_id,
                    principalSchema: "wiki",
                    principalTable: "page_comments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(name: "ix_page_comments_author_id", schema: "wiki", table: "page_comments", column: "author_id");

        migrationBuilder.CreateIndex(
            name: "ix_page_comments_page_id_created_at",
            schema: "wiki",
            table: "page_comments",
            columns: new[] { "page_id", "created_at" }
        );

        migrationBuilder.CreateIndex(
            name: "ix_page_comments_resolved_by_id",
            schema: "wiki",
            table: "page_comments",
            column: "resolved_by_id"
        );

        migrationBuilder.CreateIndex(name: "ix_page_comments_thread_id", schema: "wiki", table: "page_comments", column: "thread_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "page_comments", schema: "wiki");
    }
}
